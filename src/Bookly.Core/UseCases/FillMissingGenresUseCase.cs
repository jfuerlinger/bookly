using Bookly.Core.Data;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class FillMissingGenresUseCase(
    GenreLookup lookup, BooklyDbContext dbContext, TimeProvider timeProvider) : IFillMissingGenresUseCase
{
    private const int BatchSize = 50;
    // The catalogs are free of charge, so they are asked slowly.
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryWithoutGenres = TimeSpan.FromDays(90);

    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var due = await dbContext.Books
            .Where(b => b.NormalizedIsbn != null && b.Genres.Count == 0)
            .Where(b => b.GenresRetryAtUtc == null || b.GenresRetryAtUtc <= now)
            .GroupBy(b => b.NormalizedIsbn!)
            .OrderByDescending(g => g.Max(b => b.Id))
            .Select(g => g.Key)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var filled = 0;
        foreach (var isbn in due)
        {
            var (genres, failed) = await lookup.FindAsync(isbn, cancellationToken);

            // Read only now, so that a choice the user made meanwhile stays
            var books = await dbContext.Books
                .Where(b => b.NormalizedIsbn == isbn && b.Genres.Count == 0)
                .Where(b => b.GenresRetryAtUtc == null || b.GenresRetryAtUtc <= now)
                .ToListAsync(cancellationToken);
            foreach (var book in books)
            {
                book.Genres = [.. genres];
                book.GenresRetryAtUtc = genres.Count > 0 ? null : now + (failed ? RetryAfterFailure : RetryWithoutGenres);
            }
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                filled += genres.Count > 0 ? books.Count : 0;
            }
            catch (DbUpdateConcurrencyException)
            {
                // A book was deleted meanwhile, the others follow in the next run
            }
            dbContext.ChangeTracker.Clear();

            if (isbn != due[^1])
                await Task.Delay(Pause, timeProvider, cancellationToken);
        }
        return filled;
    }
}
