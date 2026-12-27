using Bookly.Contracts;
using Bookly.Core.Entities;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public class AddBookManuallyUseCaseTests : LibraryTestBase
{
    [Fact]
    public async Task WithoutIsbn_IsStoredWithoutIsbn()
    {
        var book = await AddAsync(new() { Title = "  Kochbuch der Oma ", Authors = ["Oma", " Oma ", ""] });

        Assert.Equal("Kochbuch der Oma", book.Title);
        Assert.Null(book.NormalizedIsbn);
        Assert.Equal(["Oma"], book.Authors);
        Assert.Equal("manual", book.MetadataSource);
    }

    [Fact]
    public async Task Isbn10_IsNormalizedToIsbn13()
    {
        var book = await AddAsync(new() { Title = "Test", Isbn = TestData.ValidIsbn10 });

        Assert.Equal(TestData.ValidIsbn13, book.NormalizedIsbn);
    }

    [Fact]
    public async Task ExistingIsbn_IsConflict()
    {
        await AddAsync(new() { Title = "First", Isbn = TestData.ValidIsbn13 });

        var result = await AddManually.ExecuteAsync(
            new() { Title = "Second", Isbn = TestData.ValidIsbn13 }, TestContext.Current.CancellationToken);

        Assert.Equal(UseCaseOutcome.Conflict, result.Outcome);
        Assert.Contains("First", result.Errors["isbn"][0]);
    }

    public static TheoryData<AddBookManuallyRequest, string> InvalidRequests => new()
    {
        { new() { Title = " " }, "title" },
        { new() { Title = new string('x', BookLimits.Title + 1) }, "title" },
        { new() { Title = "T", Isbn = TestData.InvalidIsbn }, "isbn" },
        { new() { Title = "T", Rating = 6 }, "rating" },
        { new() { Title = "T", PageCount = 0 }, "pageCount" },
        { new() { Title = "T", Status = (ReadingStatus)99 }, "status" },
        { new() { Title = "T", StartedOn = new(2026, 2, 1), FinishedOn = new(2026, 1, 1) }, "finishedOn" },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests), DisableDiscoveryEnumeration = true)]
    public async Task InvalidField_IsReported(AddBookManuallyRequest request, string field)
    {
        var result = await AddManually.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UseCaseOutcome.Invalid, result.Outcome);
        Assert.Equal([field], result.Errors.Keys);
        Assert.Empty(Db.Books);
    }

    [Fact]
    public async Task FillsDatesFromStatusAndLending()
    {
        var reading = await AddAsync(new() { Title = "A", Status = ReadingStatus.Reading, LentTo = "Anna" });
        var finished = await AddAsync(new() { Title = "B", Status = ReadingStatus.Finished, FinishedOn = new(2020, 1, 1) });

        Assert.Equal(Today, reading.StartedOn);
        Assert.Equal(Today, reading.LentOn);
        Assert.Equal(new DateOnly(2020, 1, 1), finished.FinishedOn);
    }
}
