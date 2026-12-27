using Bookly.Cli.Output;
using Bookly.Contracts;
using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class AddBookManualCommand(IAddBookManuallyUseCase useCase) : ICommand
{
    public string Name => "book add-manual";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (args.Length < 1)
            return CommandErrors.Usage("book add-manual <title> --author <name>... [--subtitle <subtitle>] [--isbn <isbn>] [--status <status>] [--output json|csv|table]");

        var options = new CommandOptions(args[1..]);
        var authors = options.GetAll("--author").ToList();
        if (authors.Count == 0)
            return CommandErrors.Fail("At least one --author is required.");
        if (!options.TryGetEnum<ReadingStatus>("--status", out var status))
            return CommandErrors.InvalidStatus();

        try
        {
            var result = await useCase.ExecuteAsync(
                new AddBookManuallyRequest
                {
                    Title = args[0],
                    Subtitle = options.Get("--subtitle"),
                    Authors = authors,
                    Isbn = options.Get("--isbn"),
                    Status = status ?? ReadingStatus.Unread,
                },
                cancellationToken);

            if (result.Outcome != UseCaseOutcome.Success)
                return CommandErrors.Validation(result.Errors);

            Console.WriteLine(BookOutput.Format([result.Value!], options.Get("--output")));
            return 0;
        }
        catch (Exception ex)
        {
            return CommandErrors.System(ex);
        }
    }
}
