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
        if (!IsEnabled(configuration) || ToIsbn10(isbn) is not { } isbn10)
            return null;

        if (access.TryGetCached(isbn, out var cached))
            return cached;

        if (access.IsPaused || !await access.WaitForTurnAsync(cancellationToken) || access.IsPaused)
        {
            logger.LogInformation("Amazon skipped for ISBN {Isbn}: paused or too many lookups at once", isbn);
            return null;
        }

        try
        {
            return await FetchAsync(isbn, isbn10, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            access.Pause(PauseAfterFailure);
            throw;
        }
    }

    private async Task<BookMetadata?> FetchAsync(string isbn, string isbn10, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"https://www.amazon.de/dp/{isbn10}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            access.Remember(isbn, null);
            return null;
        }

        if (response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.Forbidden
            or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            return Blocked(response.StatusCode);

        response.EnsureSuccessStatusCode();

        var page = AmazonProductPage.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        // Captcha and "continue shopping" pages come with status 200, but without a product.
        if (page.Title is null)
            return Blocked(response.StatusCode);

        var metadata = page.IsAbout(isbn, isbn10) ? page.ToMetadata(isbn, isbn10, SourceName) : null;
        access.Remember(isbn, metadata);
        return metadata;
    }

    private BookMetadata? Blocked(HttpStatusCode status)
    {
        access.Pause(PauseAfterBlock);
        logger.LogWarning("Amazon returned no product page (status {Status}), pausing for {Pause}", (int)status, PauseAfterBlock);
        return null;
    }
}
