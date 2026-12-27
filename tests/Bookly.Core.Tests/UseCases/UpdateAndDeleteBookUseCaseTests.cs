using Bookly.Contracts;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public class UpdateAndDeleteBookUseCaseTests : LibraryTestBase
{
    private Task<UseCaseResult<BookDto>> UpdateAsync(int id, BookInput input) =>
        new UpdateBookUseCase(Books, Authors, Db, Time).ExecuteAsync(id, input, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Update_ReplacesFieldsAndAuthors()
    {
        var book = await AddAsync(new() { Title = "Old", Authors = ["Keep", "Remove"] });

        var result = await UpdateAsync(book.Id, new() { Title = "New", Authors = ["Keep", "Add"], Rating = 4 });

        Assert.Equal(UseCaseOutcome.Success, result.Outcome);
        Db.ChangeTracker.Clear();
        var stored = (await new GetBookUseCase(Books).ExecuteAsync(book.Id, TestContext.Current.CancellationToken))!;
        Assert.Equal("New", stored.Title);
        Assert.Equal(4, stored.Rating);
        Assert.Equal(["Add", "Keep"], stored.Authors.Order());
    }

    [Fact]
    public async Task Update_ToFinished_SetsFinishDateOnce()
    {
        var book = await AddAsync(new() { Title = "T", Status = ReadingStatus.Reading });

        var finished = (await UpdateAsync(book.Id, BookInput.From(book) with { Status = ReadingStatus.Finished })).Value!;
        Assert.Equal(Today, finished.FinishedOn);

        // Clearing the date later must stick.
        var cleared = (await UpdateAsync(book.Id, BookInput.From(finished) with { FinishedOn = null })).Value!;
        Assert.Null(cleared.FinishedOn);
    }

    [Fact]
    public async Task Update_InvalidOrMissing_ChangesNothing()
    {
        var book = await AddAsync(new() { Title = "Old" });

        Assert.Equal(UseCaseOutcome.Invalid, (await UpdateAsync(book.Id, new() { Title = "" })).Outcome);
        Assert.Equal(UseCaseOutcome.NotFound, (await UpdateAsync(4711, new() { Title = "New" })).Outcome);
        Assert.Equal("Old", Assert.Single(Db.Books).Title);
    }

    [Fact]
    public async Task Delete_RemovesBook_AndReportsMissing()
    {
        var book = await AddAsync(new() { Title = "T", Authors = ["A"] });
        var delete = new DeleteBookUseCase(Books, Db);

        Assert.True(await delete.ExecuteAsync(book.Id, TestContext.Current.CancellationToken));
        Assert.False(await delete.ExecuteAsync(book.Id, TestContext.Current.CancellationToken));
        Assert.Empty(Db.Books);
    }
}
