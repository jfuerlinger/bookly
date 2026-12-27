using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class LoadCoverUseCase(
    CoverLookup coverLookup,
    ICoverDownloader downloader,
    BooklyDbContext dbContext,
    TimeProvider timeProvider) : ILoadCoverUseCase
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetryWithoutCover = TimeSpan.FromDays(7);

    public async Task<CoverFile?> ExecuteAsync(int bookId, CancellationToken cancellationToken = default)
    {
        var stored = await dbContext.CoverImages.AsNoTracking()
            .Where(c => c.BookId == bookId)
            .Where(c => dbContext.Books.Any(b => b.Id == bookId
                && (b.CoverLargeUrl ?? b.CoverMediumUrl ?? b.CoverSmallUrl) == c.SourceUrl))
            .FirstOrDefaultAsync(cancellationToken);
        if (stored is not null)
            return new CoverFile(stored.Content, stored.ContentType);

        var book = await dbContext.Books
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (book is null || book.CoverRetryAtUtc > now)
            return null;

        if (SourceUrl(book) is null && !await FindUrlAsync(book, now, cancellationToken))
        {
            await SaveAsync(cancellationToken);
            return null;
        }

        var url = SourceUrl(book)!;
        var file = await downloader.DownloadAsync(url, cancellationToken);
        if (file is null)
        {
            book.CoverRetryAtUtc = now + RetryAfterFailure;
        }
        else
        {
            book.CoverRetryAtUtc = null;
            var image = await dbContext.CoverImages.FindAsync([bookId], cancellationToken);
            if (image is null)
            {
                dbContext.CoverImages.Add(new BookCoverImage
                {
                    BookId = bookId, SourceUrl = url, ContentType = file.ContentType, Content = file.Content,
                });
            }
            else
            {
                (image.SourceUrl, image.ContentType, image.Content) = (url, file.ContentType, file.Content);
            }
        }

        await SaveAsync(cancellationToken);
        return file;
    }

    private async Task<bool> FindUrlAsync(Book book, DateTime now, CancellationToken cancellationToken)
    {
        var query = new CoverQuery(book.NormalizedIsbn, book.Title, [.. book.BookAuthors.Select(ba => ba.Author.Name)]);
        var (cover, failed) = await coverLookup.FindAsync(query, cancellationToken);

        book.CoverSmallUrl = Short(cover?.SmallUrl);
        book.CoverMediumUrl = Short(cover?.MediumUrl);
        book.CoverLargeUrl = Short(cover?.LargeUrl);
        if (SourceUrl(book) is not null)
            return true;

        book.CoverRetryAtUtc = now + (failed ? RetryAfterFailure : RetryWithoutCover);
        return false;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The book was deleted meanwhile, or a parallel request stored the same cover first.
            dbContext.ChangeTracker.Clear();
        }
    }

    private static string? SourceUrl(Book book) => book.CoverLargeUrl ?? book.CoverMediumUrl ?? book.CoverSmallUrl;

    private static string? Short(string? url) => url?.Length <= BookLimits.CoverUrl ? url : null;
}
