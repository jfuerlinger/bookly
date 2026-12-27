using Bookly.Core.Models;

namespace Bookly.Core.Services;

public sealed class IsbnMetadataService(BookLookupOrchestrator orchestrator, CoverLookup coverLookup) : IIsbnMetadataService
{
    // Someone is waiting at the scanner; a cover that takes longer is added in the background.
    private static readonly TimeSpan CoverBudget = TimeSpan.FromSeconds(5);

    public async Task<BookMetadata?> ResolveIsbnAsync(string isbn, CancellationToken cancellationToken = default)
    {
        var metadata = await orchestrator.LookupAsync(isbn, cancellationToken);
        if (metadata is null || (metadata.CoverLargeUrl ?? metadata.CoverMediumUrl ?? metadata.CoverSmallUrl) is not null)
            return metadata;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(CoverBudget);
        try
        {
            var query = new CoverQuery(isbn, metadata.Title, metadata.Authors);
            return (await coverLookup.FindAsync(query, budget.Token)).Cover is { } cover
                ? metadata with { CoverSmallUrl = cover.SmallUrl, CoverMediumUrl = cover.MediumUrl, CoverLargeUrl = cover.LargeUrl }
                : metadata;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return metadata;
        }
    }
}
