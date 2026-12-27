using Bookly.Cli.Commands.Books;
using Bookly.Contracts;
using Bookly.Core.UseCases;
using Moq;

namespace Bookly.Cli.Tests.Commands;

public class ListBooksCommandTests
{
    private readonly Mock<IListBooksUseCase> _useCase = new();
    private readonly ListBooksCommand _command;

    public ListBooksCommandTests()
    {
        _command = new ListBooksCommand(_useCase.Object);
    }

    [Fact]
    public async Task ListBooks_EmptyResult_ExitCode0()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<BookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page());

        var exitCode = await _command.ExecuteAsync([], CancellationToken.None);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task ListBooks_WithBooks_ExitCode0()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<BookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(MakeBook("Test Book", "9780306406157", ["Author One"])));

        var exitCode = await _command.ExecuteAsync([], CancellationToken.None);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task ListBooks_JsonFormat_ExitCode0()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<BookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page());

        var exitCode = await _command.ExecuteAsync(["--output", "json"], CancellationToken.None);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task ListBooks_Args_PassedToUseCase()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<BookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page());

        await _command.ExecuteAsync(["--skip", "5", "--take", "15", "--search", "ende", "--status", "finished", "--lent"], CancellationToken.None);

        _useCase.Verify(u => u.ExecuteAsync(
            new BookQuery { Skip = 5, Take = 15, Search = "ende", Status = ReadingStatus.Finished, LentOnly = true },
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("7")]
    public async Task ListBooks_UnknownStatus_ExitCode1(string status)
    {
        var exitCode = await _command.ExecuteAsync(["--status", status], CancellationToken.None);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task ListBooks_UseCaseThrows_ReturnsExitCode2()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<BookQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db error"));

        var exitCode = await _command.ExecuteAsync([], CancellationToken.None);

        Assert.Equal(2, exitCode);
    }

    private static PagedResult<BookDto> Page(params BookDto[] books) => new(books, books.Length);

    private static BookDto MakeBook(string title, string isbn, List<string> authors) => new()
    {
        Id = 1,
        Title = title,
        NormalizedIsbn = isbn,
        Authors = authors,
        MetadataSource = "test",
    };
}
