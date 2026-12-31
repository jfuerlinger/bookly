using Bookly.Contracts;
using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

/// <param name="Failed">A catalog could not answer, so asking again soon is worthwhile.</param>
public sealed record GenreLookupResult(IReadOnlyList<Genre> Genres, bool Failed);

/// <summary>Asks the catalogs for the genres of one book; the first that knows some wins.</summary>
public sealed class GenreLookup(IEnumerable<IBookMetadataProvider> providers, ILogger<GenreLookup> logger)
{
    public async Task<GenreLookupResult> FindAsync(string isbn, CancellationToken cancellationToken = default)
    {
        var failed = false;
        // Amazon delivers no genres and must not be asked without need
        foreach (var provider in providers.Where(p => p is not AmazonProvider).OrderByDescending(p => p.KnowsBest(isbn)))
        {
            try
            {
                if (await provider.LookupAsync(isbn, cancellationToken) is { Genres: { Count: > 0 } genres })
                    return new GenreLookupResult(genres, failed);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                failed = true;
                logger.LogWarning(ex, "Provider {Provider} failed to deliver genres for ISBN {Isbn}", provider.SourceName, isbn);
            }
        }
        return new GenreLookupResult([], failed);
    }
}
