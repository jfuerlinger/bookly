using Bookly.Core.Models;
using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

/// <summary>
/// Asks the providers in order. The first hit wins; later providers are only asked
/// to fill fields that are still missing (Open Library often lacks descriptions of German editions).
/// </summary>
public sealed class BookLookupOrchestrator(
    IEnumerable<IBookMetadataProvider> providers,
    ILogger<BookLookupOrchestrator> logger)
{
    public async Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default)
    {
        BookMetadata? merged = null;

        foreach (var provider in providers.OrderByDescending(p => p.KnowsBest(isbn)))
        {
            var result = await TryLookupAsync(provider, isbn, cancellationToken);
            if (result is null)
                continue;

            merged = merged is null ? result : FillGaps(merged, result);
            if (IsComplete(merged))
                break;
        }

        if (merged is null)
            logger.LogWarning("No provider returned metadata for ISBN {Isbn}", isbn);

        return merged;
    }

    private async Task<BookMetadata?> TryLookupAsync(
        IBookMetadataProvider provider, string isbn, CancellationToken cancellationToken)
    {
        try
        {
            var result = await provider.LookupAsync(isbn, cancellationToken);
            logger.LogInformation("Provider {Provider} for ISBN {Isbn}: {Result}",
                provider.SourceName, isbn, result is null ? "no result" : "found");
            return result;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Provider {Provider} failed for ISBN {Isbn}, falling back",
                provider.SourceName, isbn);
            return null;
        }
    }

    private static bool IsComplete(BookMetadata m) =>
        m.Authors.Count > 0 && m.Description is not null && m.PageCount is not null
        && (m.CoverMediumUrl ?? m.CoverLargeUrl ?? m.CoverSmallUrl) is not null;

    private static BookMetadata FillGaps(BookMetadata first, BookMetadata other)
    {
        var hasCover = (first.CoverMediumUrl ?? first.CoverLargeUrl ?? first.CoverSmallUrl) is not null;
        return first with
        {
            Isbn10 = first.Isbn10 ?? other.Isbn10,
            Isbn13 = first.Isbn13 ?? other.Isbn13,
            Subtitle = first.Subtitle ?? other.Subtitle,
            Authors = first.Authors.Count > 0 ? first.Authors : other.Authors,
            Publisher = first.Publisher ?? other.Publisher,
            PublishedOn = first.PublishedOn ?? other.PublishedOn,
            Language = first.Language ?? other.Language,
            PageCount = first.PageCount ?? other.PageCount,
            Description = first.Description ?? other.Description,
            Genres = first.Genres.Count > 0 ? first.Genres : other.Genres,
            CoverSmallUrl = hasCover ? first.CoverSmallUrl : other.CoverSmallUrl,
            CoverMediumUrl = hasCover ? first.CoverMediumUrl : other.CoverMediumUrl,
            CoverLargeUrl = hasCover ? first.CoverLargeUrl : other.CoverLargeUrl,
        };
    }
}
