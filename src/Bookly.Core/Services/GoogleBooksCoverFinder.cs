using System.Text.Json;
using Bookly.Core.Models;

namespace Bookly.Core.Services;

/// <summary>
/// Google's "dynamic links" know the cover of an edition and, unlike the Books API, need no key.
/// https://developers.google.com/books/docs/dynamic-links
/// </summary>
public sealed class GoogleBooksCoverFinder(HttpClient httpClient) : ICoverFinder
{
    public string SourceName => "GoogleBooks";

    public async Task<BookCover?> FindAsync(CoverQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Isbn is null)
            return null;

        var key = $"ISBN:{query.Isbn}";
        var script = await httpClient.GetStringAsync(
            $"https://books.google.com/books?bibkeys={key}&jscmd=viewapi", cancellationToken);

        // The answer is a script: var _GBSBookInfo = {...};
        var start = script.IndexOf('{');
        var end = script.LastIndexOf('}');
        if (start < 0 || end < start)
            throw new JsonException("Google Books did not return book data.");

        using var json = JsonDocument.Parse(script.AsMemory(start, end - start + 1));
        if (!json.RootElement.TryGetProperty(key, out var book)
            || CoverUrl.ToHttps(book.GetPropertyOrDefault("thumbnail_url")) is not { } thumbnail)
        {
            return null;
        }

        var large = thumbnail.Replace("&zoom=5", "&zoom=0", StringComparison.Ordinal);
        return new BookCover(thumbnail, thumbnail, await IsCoverAsync(large, cancellationToken) ? large : thumbnail);
    }

    /// <summary>Only some books have a large image; for the others Google sends a PNG saying "image not available".</summary>
    private async Task<bool> IsCoverAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "image/jpeg";
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }
}
