using Bookly.Cli.Output;
using Bookly.Contracts;
using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class UpdateBookCommand(IGetBookUseCase getBook, IUpdateBookUseCase updateBook) : ICommand
{
    public string Name => "book update";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (args.Length < 1 || !int.TryParse(args[0], out var id))
            return CommandErrors.Usage("book update <id> [--title <title>] [--subtitle <subtitle>] [--status <status>] [--rating <1-5>] [--output json|csv|table]");

        var options = new CommandOptions(args[1..]);
        if (!options.TryGetEnum<ReadingStatus>("--status", out var status))
            return CommandErrors.InvalidStatus();
        var ratingText = options.Get("--rating");
        if (!int.TryParse(ratingText ?? "0", out var rating))
            return CommandErrors.Fail("--rating must be a number from 1 to 5.");

        try
        {
            var book = await getBook.ExecuteAsync(id, cancellationToken);
            if (book is null)
                return CommandErrors.Fail($"Book with ID {id} not found.");

            var current = BookInput.From(book);
            var result = await updateBook.ExecuteAsync(
                id,
                current with
                {
                    Title = options.Get("--title") ?? current.Title,
                    Subtitle = options.Get("--subtitle") ?? current.Subtitle,
                    Status = status ?? current.Status,
                    Rating = ratingText is null ? current.Rating : rating,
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
