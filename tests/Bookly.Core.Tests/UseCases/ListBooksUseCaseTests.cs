using Bookly.Contracts;
using Bookly.Core.Tests.Builders;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public class ListBooksUseCaseTests : LibraryTestBase
{
    private Task<PagedResult<BookDto>> ListAsync(BookQuery query) =>
        new ListBooksUseCase(Books).ExecuteAsync(query, TestContext.Current.CancellationToken);

    private async Task SeedAsync(params BookBuilder[] books)
    {
        Db.Books.AddRange(books.Select(b => b.Build()));
        await Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static BookBuilder Book(string title, params string[] authors) =>
        new BookBuilder().WithTitle(title).WithIsbn(null).WithAuthors(authors);

    [Fact]
    public async Task EmptyLibrary_ReturnsEmptyPage()
    {
        var page = await ListAsync(new BookQuery());

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task ReturnsMappedDtos()
    {
        await SeedAsync(Book("Test Title", "Author One", "Author Two")
            .WithIsbn(TestData.ValidIsbn13)
            .With(b => b.CoverMediumUrl = "https://example.com/m.jpg"));

        var book = Assert.Single((await ListAsync(new BookQuery())).Items);

        Assert.Equal("Test Title", book.Title);
        Assert.Equal(["Author One", "Author Two"], book.Authors.Order());
        Assert.Equal(TestData.ValidIsbn13, book.NormalizedIsbn);
        Assert.Equal("https://example.com/m.jpg", book.CoverMediumUrl);
    }

    [Fact]
    public async Task SkipAndTake_ReturnPageButTotalOfAll()
    {
        await SeedAsync([.. Enumerable.Range(0, 5).Select(i => Book($"Book {i}"))]);

        var page = await ListAsync(new BookQuery { Sort = BookSort.Title, Skip = 3, Take = 10 });

        Assert.Equal(["Book 3", "Book 4"], page.Items.Select(b => b.Title));
        Assert.Equal(5, page.TotalCount);
    }

    [Fact]
    public async Task OutOfRangePaging_IsClamped()
    {
        await SeedAsync(Book("A"), Book("B"));

        var page = await ListAsync(new BookQuery { Skip = -5, Take = 0 });

        Assert.Single(page.Items);
    }

    [Theory]
    [InlineData("ringe")]
    [InlineData("tolkien ringe")]
    [InlineData("978-0-306-40615-7")]
    public async Task Search_MatchesEveryWordInAnyField(string search)
    {
        await SeedAsync(
            Book("Der Herr der Ringe", "J. R. R. Tolkien").WithIsbn(TestData.ValidIsbn13),
            Book("Momo", "Michael Ende"));

        var book = Assert.Single((await ListAsync(new BookQuery { Search = search })).Items);

        Assert.Equal("Der Herr der Ringe", book.Title);
    }

    [Theory]
    [InlineData("9780306406157")]
    [InlineData("978 0 306 40615 7")]
    [InlineData("0306406152")]
    [InlineData("0-306-40615-2")]
    [InlineData(" 0 306 40615 2 ")]
    public async Task Search_FindsCompleteIsbnInAnyNotation(string search)
    {
        await SeedAsync(
            Book("Found").WithIsbn(TestData.ValidIsbn13).With(b => b.Isbn10 = null),
            Book("978 0 306"));

        var book = Assert.Single((await ListAsync(new BookQuery { Search = search })).Items);

        Assert.Equal("Found", book.Title);
    }

    [Fact]
    public async Task Filters_ByStatusAndLent()
    {
        await SeedAsync(
            Book("Read").WithStatus(ReadingStatus.Finished),
            Book("Read and lent").WithStatus(ReadingStatus.Finished).With(b => b.LentTo = "Anna"),
            Book("Unread"));

        var finished = await ListAsync(new BookQuery { Status = ReadingStatus.Finished });
        var lent = await ListAsync(new BookQuery { LentOnly = true });

        Assert.Equal(2, finished.TotalCount);
        Assert.Equal("Read and lent", Assert.Single(lent.Items).Title);
    }

    [Theory]
    [InlineData(BookSort.Title, "A,B,C")]
    [InlineData(BookSort.Author, "C,A,B")]
    [InlineData(BookSort.Rating, "B,A,C")]
    [InlineData(BookSort.Newest, "C,B,A")]
    public async Task Sorts(BookSort sort, string expected)
    {
        await SeedAsync(
            Book("A", "Mann").With(b => { b.Rating = 3; b.CreatedAtUtc = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc); }),
            Book("B", "Zweig").With(b => { b.Rating = 5; b.CreatedAtUtc = new(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc); }),
            Book("C", "Ende").With(b => b.CreatedAtUtc = new(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc)));

        var page = await ListAsync(new BookQuery { Sort = sort });

        Assert.Equal(expected, string.Join(",", page.Items.Select(b => b.Title)));
    }
}
