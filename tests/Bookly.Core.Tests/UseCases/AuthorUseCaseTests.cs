using Bookly.Contracts;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public sealed class AuthorUseCaseTests : LibraryTestBase
{
    [Fact]
    public async Task List_SearchesSortsPagesAndCountsBooks()
    {
        await AddAsync(new() { Title = "Momo", Authors = ["Michael Ende"] });
        await AddAsync(new() { Title = "Jim Knopf", Authors = ["Michael Ende"] });
        await AddAsync(new() { Title = "Schachnovelle", Authors = ["Stefan Zweig"] });
        var list = new ListAuthorsUseCase(Db, User);

        var all = await list.ExecuteAsync(null, 0, 24);
        Assert.Equal([("Michael Ende", 2), ("Stefan Zweig", 1)], all.Items.Select(a => (a.Name, a.BookCount)));
        Assert.Equal("Stefan Zweig", Assert.Single((await list.ExecuteAsync("ZWEIG", -5, 24)).Items).Name);

        var second = await list.ExecuteAsync(null, 1, 0);
        Assert.Equal("Stefan Zweig", Assert.Single(second.Items).Name);
        Assert.Equal(2, second.TotalCount);
    }

    [Fact]
    public async Task Add_TrimsAndRejectsBlankTooLongAndDuplicate()
    {
        var add = new AddAuthorUseCase(Authors, Db);

        Assert.Equal("Astrid Lindgren", (await add.ExecuteAsync(new() { Name = " Astrid Lindgren " })).Value!.Name);
        Assert.Equal(UseCaseOutcome.Conflict, (await add.ExecuteAsync(new() { Name = "Astrid Lindgren" })).Outcome);
        Assert.Equal(UseCaseOutcome.Invalid, (await add.ExecuteAsync(new() { Name = " " })).Outcome);
        Assert.Equal(UseCaseOutcome.Invalid, (await add.ExecuteAsync(new() { Name = new string('x', 301) })).Outcome);
    }

    [Fact]
    public async Task Update_RenamesOnAllBooks_ButNotToAnExistingName()
    {
        await AddAsync(new() { Title = "Momo", Authors = ["Ende, Michael"] });
        await AddAsync(new() { Title = "Schachnovelle", Authors = ["Stefan Zweig"] });
        var id = (await Authors.GetAuthorByNameAsync("Ende, Michael"))!.Id;
        var update = new UpdateAuthorUseCase(Authors, Db);

        var renamed = await update.ExecuteAsync(id, new() { Name = "Michael Ende" });

        Assert.Equal(1, renamed.Value!.BookCount);
        Assert.Equal("Michael Ende", (await new GetAuthorUseCase(Db, User).ExecuteAsync(id))!.Name);
        Assert.Equal(UseCaseOutcome.Success, (await update.ExecuteAsync(id, new() { Name = "Michael Ende" })).Outcome);
        Assert.Equal(UseCaseOutcome.Conflict, (await update.ExecuteAsync(id, new() { Name = "Stefan Zweig" })).Outcome);
        Assert.Equal(UseCaseOutcome.NotFound, (await update.ExecuteAsync(999, new() { Name = "Wer" })).Outcome);
    }

    [Fact]
    public async Task Delete_KeepsTheBooks()
    {
        var book = await AddAsync(new() { Title = "Momo", Authors = ["Michael Ende"] });
        var id = (await Authors.GetAuthorByNameAsync("Michael Ende"))!.Id;
        var delete = new DeleteAuthorUseCase(Authors, Db);

        Assert.True(await delete.ExecuteAsync(id));
        Assert.False(await delete.ExecuteAsync(id));
        Assert.Empty((await new GetBookUseCase(Books).ExecuteAsync(book.Id))!.Authors);
    }
}
