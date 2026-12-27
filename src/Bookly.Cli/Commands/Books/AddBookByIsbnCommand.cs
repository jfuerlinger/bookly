using Bookly.Cli.Output;
using Bookly.Contracts;
using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class AddBookByIsbnCommand(IAddBookUseCase useCase) : ICommand
{
    public string Name => "book add-by-isbn";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (args.Length < 1)
            return CommandErrors.Usage("book add-by-isbn <isbn> [--title <title>] [--author <name>]... [--status <status>] [--output json|csv|table]");

        var options = new CommandOptions(args[1..]);
        if (!options.TryGetEnum<ReadingStatus>("--status", out var status))
            return CommandErrors.InvalidStatus();

        try
        {
            var authors = options.GetAll("--author").ToList();
            var result = await useCase.ExecuteAsync(
                args[0],
                options.Get("--title"),
                authors.Count > 0 ? authors : null,
                status ?? ReadingStatus.Unread,
                cancellationToken);

            if (result.Book is null)
                return CommandErrors.Fail(result.Error ?? "Unexpected error.");

            Console.WriteLine(BookOutput.Format([result.Book.ToDto()], options.Get("--output")));
            return 0;
        }
        catch (Exception ex)
        {
            return CommandErrors.System(ex);
        }
    }
}
