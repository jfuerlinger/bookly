using Bookly.Cli.Output;
using Bookly.Contracts;
using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class ListBooksCommand(IListBooksUseCase useCase) : ICommand
{
    public string Name => "book list";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var options = new CommandOptions(args);
        if (!options.TryGetEnum<ReadingStatus>("--status", out var status))
            return CommandErrors.InvalidStatus();

        try
        {
            var page = await useCase.ExecuteAsync(
                new BookQuery
                {
                    Search = options.Get("--search"),
                    Status = status,
                    LentOnly = args.Contains("--lent"),
                    Skip = options.GetInt("--skip", 0),
                    Take = options.GetInt("--take", 20),
                },
                cancellationToken);

            Console.WriteLine(BookOutput.Format(page.Items, options.Get("--output")));
            return 0;
        }
        catch (Exception ex)
        {
            return CommandErrors.System(ex);
        }
    }
}
