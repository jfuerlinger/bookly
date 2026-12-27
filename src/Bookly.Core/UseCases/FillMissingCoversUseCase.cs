using Bookly.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class FillMissingCoversUseCase(
    ILoadCoverUseCase loadCover,
    BooklyDbContext dbContext,
    TimeProvider timeProvider) : IFillMissingCoversUseCase
{
    // The catalogs are free of charge, so they are asked slowly.
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var due = await dbContext.Books
            .Where(b => b.CoverRetryAtUtc == null || b.CoverRetryAtUtc <= now)
            .Where(b => !dbContext.CoverImages.Any(c => c.BookId == b.Id))
            .OrderByDescending(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        var loaded = 0;
        foreach (var id in due)
        {
            if (await loadCover.ExecuteAsync(id, cancellationToken) is not null)
                loaded++;
            dbContext.ChangeTracker.Clear();

            if (id != due[^1])
                await Task.Delay(Pause, timeProvider, cancellationToken);
        }
        return loaded;
    }
}
