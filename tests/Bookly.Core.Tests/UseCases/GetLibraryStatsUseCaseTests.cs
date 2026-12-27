using Bookly.Contracts;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public class GetLibraryStatsUseCaseTests : LibraryTestBase
{
    private Task<LibraryStatsDto> StatsAsync() =>
        new GetLibraryStatsUseCase(Db, User, Time).ExecuteAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task EmptyLibrary_HasZerosAndTwelveMonths()
    {
        var stats = await StatsAsync();

        Assert.Equal(0, stats.OwnedBooks);
        Assert.Null(stats.AverageRating);
        Assert.Equal(12, stats.FinishedPerMonth.Count);
        Assert.Equal((2025, 7), (stats.FinishedPerMonth[0].Year, stats.FinishedPerMonth[0].Month));
        Assert.Equal((2026, 6), (stats.FinishedPerMonth[^1].Year, stats.FinishedPerMonth[^1].Month));
    }

    [Fact]
    public async Task CountsBooks()
    {
        await AddAsync(new() { Title = "This year", Authors = ["Ende"], Status = ReadingStatus.Finished, FinishedOn = new(2026, 6, 1), PageCount = 300, Rating = 5 });
        await AddAsync(new() { Title = "Last year", Authors = ["Ende"], Status = ReadingStatus.Finished, FinishedOn = new(2025, 12, 31), PageCount = 100, Rating = 2 });
        await AddAsync(new() { Title = "Long ago", Status = ReadingStatus.Finished, FinishedOn = new(2010, 1, 1) });
        await AddAsync(new() { Title = "Unread", Authors = ["Zweig"], LentTo = "Anna" });
        await AddAsync(new() { Title = "Wish", Authors = ["Zweig"], Status = ReadingStatus.Wishlist });

        var stats = await StatsAsync();

        Assert.Equal(4, stats.OwnedBooks);
        Assert.Equal(3, stats.Finished);
        Assert.Equal(1, stats.Unread);
        Assert.Equal(1, stats.Wishlist);
        Assert.Equal(1, stats.Lent);
        Assert.Equal(1, stats.FinishedThisYear);
        Assert.Equal(300, stats.PagesReadThisYear);
        Assert.Equal(3.5, stats.AverageRating);
        Assert.Equal(2, stats.FinishedPerMonth.Sum(m => m.Count));
        Assert.Equal([new AuthorCount("Ende", 2), new AuthorCount("Zweig", 1)], stats.TopAuthors);
    }
}
