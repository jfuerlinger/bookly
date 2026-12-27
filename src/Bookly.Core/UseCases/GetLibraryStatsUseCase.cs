using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class GetLibraryStatsUseCase(
    BooklyDbContext dbContext, CurrentUser user, TimeProvider timeProvider) : IGetLibraryStatsUseCase
{
    private const int TopAuthorCount = 5;
    private const int MonthsShown = 12;

    public async Task<LibraryStatsDto> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var today = timeProvider.Today();
        var startOfYear = new DateOnly(today.Year, 1, 1);
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1 - MonthsShown);

        var books = dbContext.Books.AsNoTracking().Where(b => b.OwnerId == user.Id);

        var byStatus = await books
            .GroupBy(b => b.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, cancellationToken);

        var finished = await books
            .Where(b => b.Status == ReadingStatus.Finished && b.FinishedOn != null)
            .Where(b => b.FinishedOn >= firstMonth || b.FinishedOn >= startOfYear)
            .Select(b => new { FinishedOn = b.FinishedOn!.Value, Pages = b.PageCount ?? 0 })
            .ToListAsync(cancellationToken);

        var finishedThisYear = finished.Where(b => b.FinishedOn >= startOfYear && b.FinishedOn <= today).ToList();
        var perMonth = finished.ToLookup(b => (b.FinishedOn.Year, b.FinishedOn.Month));

        var topAuthors = await dbContext.BookAuthors
            .Where(ba => ba.Book.OwnerId == user.Id && ba.Book.Status != ReadingStatus.Wishlist)
            .GroupBy(ba => ba.Author.Name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(a => a.Count).ThenBy(a => a.Name)
            .Take(TopAuthorCount)
            .ToListAsync(cancellationToken);

        return new LibraryStatsDto
        {
            OwnedBooks = byStatus.Where(s => s.Key != ReadingStatus.Wishlist).Sum(s => s.Value),
            Unread = byStatus.GetValueOrDefault(ReadingStatus.Unread),
            Reading = byStatus.GetValueOrDefault(ReadingStatus.Reading),
            Finished = byStatus.GetValueOrDefault(ReadingStatus.Finished),
            Wishlist = byStatus.GetValueOrDefault(ReadingStatus.Wishlist),
            Lent = await books.CountAsync(b => b.LentTo != null, cancellationToken),
            FinishedThisYear = finishedThisYear.Count,
            PagesReadThisYear = finishedThisYear.Sum(b => b.Pages),
            AverageRating = await books.AverageAsync(b => (double?)b.Rating, cancellationToken),
            FinishedPerMonth =
            [
                .. Enumerable.Range(0, MonthsShown)
                    .Select(i => firstMonth.AddMonths(i))
                    .Select(m => new MonthCount(m.Year, m.Month, perMonth[(m.Year, m.Month)].Count())),
            ],
            TopAuthors = [.. topAuthors.Select(a => new AuthorCount(a.Name, a.Count))],
        };
    }
}
