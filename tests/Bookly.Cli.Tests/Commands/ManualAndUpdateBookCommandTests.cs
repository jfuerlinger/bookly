using Bookly.Cli.Commands.Books;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Services;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Cli.Tests.Commands;

public sealed class ManualAndUpdateBookCommandTests : IDisposable
{
    private readonly BooklyDbContext _db = new(
        new DbContextOptionsBuilder<BooklyDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly AddBookManualCommand _add;
    private readonly UpdateBookCommand _update;

    public ManualAndUpdateBookCommandTests()
    {
        var books = new BookRepository(_db);
        var authors = new AuthorRepository(_db);
        _add = new AddBookManualCommand(new AddBookManuallyUseCase(books, authors, _db, TimeProvider.System));
        _update = new UpdateBookCommand(
            new GetBookUseCase(books), new UpdateBookUseCase(books, authors, _db, TimeProvider.System));
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task AddManual_StoresBookWithoutIsbn()
    {
        var exitCode = await _add.ExecuteAsync(
            ["Kochbuch", "--author", "Oma", "--author", "Opa", "--status", "reading"], TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        var book = await _db.Books.Include(b => b.BookAuthors).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Null(book.NormalizedIsbn);
        Assert.Equal(2, book.BookAuthors.Count);
        Assert.Equal(ReadingStatus.Reading, book.Status);
    }

    [Fact]
    public async Task AddManual_InvalidInput_ExitCode1()
    {
        Assert.Equal(1, await _add.ExecuteAsync(["Kochbuch"], TestContext.Current.CancellationToken));
        Assert.Equal(1, await _add.ExecuteAsync(["K", "--author", "Oma", "--isbn", "1"], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Update_ChangesOnlyGivenFields()
    {
        await _add.ExecuteAsync(["Kochbuch", "--author", "Oma", "--subtitle", "Alt"], TestContext.Current.CancellationToken);
        var id = (await _db.Books.SingleAsync(TestContext.Current.CancellationToken)).Id.ToString();

        Assert.Equal(0, await _update.ExecuteAsync([id, "--rating", "4"], TestContext.Current.CancellationToken));
        Assert.Equal(1, await _update.ExecuteAsync([id, "--rating", "9"], TestContext.Current.CancellationToken));
        Assert.Equal(1, await _update.ExecuteAsync(["4711", "--rating", "4"], TestContext.Current.CancellationToken));

        var book = await _db.Books.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(4, book.Rating);
        Assert.Equal("Alt", book.Subtitle);
    }
}
