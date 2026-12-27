using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

public sealed record CoverFile(byte[] Content, string ContentType);

public interface ICoverDownloader
{
    /// <summary>Null if the image cannot be loaded or the address is not a known cover source.</summary>
    Task<CoverFile?> DownloadAsync(string url, CancellationToken cancellationToken = default);
}

public sealed class CoverDownloader(HttpClient httpClient, ILogger<CoverDownloader> logger) : ICoverDownloader
{
    public const int MaxBytes = 2 * 1024 * 1024;

    // Addresses can come from an imported file. Without this list the server could be made
    // to request any address in its own network.
    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "covers.openlibrary.org",
        "books.google.com",
        "m.media-amazon.com",
    };

    private static readonly HashSet<string> ContentTypes = ["image/jpeg", "image/png", "image/webp", "image/gif"];

    public async Task<CoverFile?> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !Hosts.Contains(uri.Host))
        {
            logger.LogWarning("Cover address {Url} is not a known source", url);
            return null;
        }

        try
        {
            // The client's MaxResponseContentBufferSize enforces the size limit
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || contentType is null || !ContentTypes.Contains(contentType))
            {
                logger.LogWarning("Cover {Url} not loaded: {Status} {ContentType}", url, (int)response.StatusCode, contentType);
                return null;
            }

            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return content.Length == 0 ? null : new CoverFile(content, contentType);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Cover {Url} could not be loaded", url);
            return null;
        }
    }
}
