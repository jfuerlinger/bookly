using Bookly.Core.Models;
using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

/// <param name="Failed">A source could not answer, so asking again soon is worthwhile.</param>
public sealed record CoverLookupResult(BookCover? Cover, bool Failed);

/// <summary>Asks the cover sources in order; the first hit wins.</summary>
public sealed class CoverLookup(IEnumerable<ICoverFinder> finders, ILogger<CoverLookup> logger)
{
    public async Task<CoverLookupResult> FindAsync(CoverQuery query, CancellationToken cancellationToken = default)
    {
        var failed = false;
        foreach (var finder in finders)
        {
            try
            {
                if (await finder.FindAsync(query, cancellationToken) is { } cover)
                {
                    logger.LogInformation("Cover for ISBN {Isbn} found at {Source}", query.Isbn, finder.SourceName);
                    return new CoverLookupResult(cover, failed);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                failed = true;
                logger.LogWarning(ex, "Cover source {Source} failed for ISBN {Isbn}", finder.SourceName, query.Isbn);
            }
        }

        return new CoverLookupResult(null, failed);
    }
}
