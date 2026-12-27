using Bookly.Core.Models;
using Microsoft.Extensions.Configuration;

namespace Bookly.Core.Services;

/// <summary>
/// Amazon's image server delivers the cover of a printed book by its ISBN-10, about 500 pixels high.
/// Switched on and off together with <see cref="AmazonProvider"/>.
/// </summary>
public sealed class AmazonCoverFinder(HttpClient httpClient, IConfiguration configuration) : ICoverFinder
{
    public string SourceName => "Amazon";

    public async Task<BookCover?> FindAsync(CoverQuery query, CancellationToken cancellationToken = default)
    {
        if (!AmazonProvider.IsEnabled(configuration) || AmazonProvider.ToIsbn10(query.Isbn) is not { } isbn10)
            return null;

        var url = $"https://m.media-amazon.com/images/P/{isbn10}.jpg";
        using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        // Without a cover the server answers with status 200 as well, but with a GIF of one pixel.
        return response.Content.Headers.ContentType?.MediaType == "image/jpeg" ? new BookCover(url, url, url) : null;
    }
}
