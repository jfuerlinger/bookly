using Bookly.Cli.Output;
using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class GetBookCommand(IGetBookUseCase useCase) : ICommand
{
    public string Name => "book get";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (args.Length < 1 || !int.TryParse(args[0], out var id))
            return CommandErrors.Usage("book get <id> [--output json|csv|table]");

        try
        {
            var book = await useCase.ExecuteAsync(id, cancellationToken);
            if (book is null)
                return CommandErrors.Fail($"Book with ID {id} not found.");

            Console.WriteLine(BookOutput.Format([book], new CommandOptions(args[1..]).Get("--output")));
            return 0;
        }
        catch (Exception ex)
        {
            return CommandErrors.System(ex);
        }
    }
}
