using System.Net;
using Bookly.Core.Isbn;
using Bookly.Core.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

/// <summary>
/// Reads the public product page on amazon.de. Amazon's terms do not permit automated access, so this
/// source is off unless <c>Amazon:Enabled</c> is set, is asked last and only one book at a time. It names
/// itself honestly and never works around a block: it then pauses and the other catalogs have to do.
/// </summary>
public sealed class AmazonProvider(
    HttpClient httpClient,
    AmazonAccess access,
    IConfiguration configuration,
    ILogger<AmazonProvider> logger) : IBookMetadataProvider
{
    private static readonly TimeSpan PauseAfterBlock = TimeSpan.FromHours(12);
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromMinutes(10);

    public string SourceName => "Amazon";

    internal static bool IsEnabled(IConfiguration configuration) =>
        bool.TryParse(configuration["Amazon:Enabled"], out var enabled) && enabled;

    /// <summary>Amazon lists printed books under their ISBN-10.</summary>
    internal static string? ToIsbn10(string? isbn) =>
        isbn?.Length == 10 ? isbn : IsbnValidator.ConvertIsbn13ToIsbn10(isbn ?? "");

    public async Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(configuration))
            return null;

        // Before the conversion: books with 979 are known only from a shared link
        if (access.TryGetCached(isbn, out var cached))
            return cached;

        if (ToIsbn10(isbn) is not { } isbn10)
            return null;

        var page = await LoadAsync(isbn10, cancellationToken);
        if (page.Outcome == PageOutcome.Unavailable)
            return null;

        var metadata = page.Content?.IsAbout(isbn, isbn10) == true ? page.Content.ToMetadata(isbn, isbn10, SourceName) : null;
        access.Remember(isbn, metadata);
        return metadata;
    }

    /// <summary>
    /// Reads the ISBN of a product that Amazon does not list under it, such as e-books and books with 979.
    /// What the page says about the book is kept for the lookup that follows.
    /// </summary>
    internal async Task<AmazonFind> FindIsbnAsync(string productNumber, CancellationToken cancellationToken)
    {
        if (!IsEnabled(configuration))
            return new(AmazonFindOutcome.Unavailable);

        if (access.TryGetCached(productNumber, out var known))
            return ToFind(known?.Isbn13);

        var page = await LoadAsync(productNumber, cancellationToken);
        if (page.Outcome == PageOutcome.Unavailable)
            return new(AmazonFindOutcome.Unavailable);

        var isbn = page.Content?.Isbn13;
        var metadata = isbn is null ? null : page.Content!.ToMetadata(isbn, ToIsbn10(isbn), SourceName);
        access.Remember(productNumber, metadata);
        if (isbn is not null)
            access.Remember(isbn, metadata);
        return ToFind(isbn);

        static AmazonFind ToFind(string? isbn) =>
            isbn is null ? new(AmazonFindOutcome.NoIsbn) : new(AmazonFindOutcome.Found, isbn);
    }

    private enum PageOutcome { Loaded, Missing, Unavailable }

    private readonly record struct Page(PageOutcome Outcome, AmazonProductPage? Content = null);

    /// <param name="productNumber">Amazon's number, the ISBN-10 for printed books.</param>
    private async Task<Page> LoadAsync(string productNumber, CancellationToken cancellationToken)
    {
        if (access.IsPaused || !await access.WaitForTurnAsync(cancellationToken) || access.IsPaused)
        {
            logger.LogInformation("Amazon skipped for product {Number}: paused or too many lookups at once", productNumber);
            return new(PageOutcome.Unavailable);
        }

        try
        {
            return await FetchAsync(productNumber, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            access.Pause(PauseAfterFailure);
            throw;
        }
    }

    private async Task<Page> FetchAsync(string productNumber, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"https://www.amazon.de/dp/{productNumber}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return new(PageOutcome.Missing);

        if (response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.Forbidden
            or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            return Blocked(response.StatusCode);

        response.EnsureSuccessStatusCode();

        var page = AmazonProductPage.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        // Captcha and "continue shopping" pages come with status 200, but without a product.
        return page.Title is null ? Blocked(response.StatusCode) : new(PageOutcome.Loaded, page);
    }

    private Page Blocked(HttpStatusCode status)
    {
        access.Pause(PauseAfterBlock);
        logger.LogWarning("Amazon returned no product page (status {Status}), pausing for {Pause}", (int)status, PauseAfterBlock);
        return new(PageOutcome.Unavailable);
    }
}
