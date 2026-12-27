using Bookly.Core.UseCases;

namespace Bookly.Cli.Commands.Books;

public sealed class DeleteBookCommand(IGetBookUseCase getBook, IDeleteBookUseCase deleteBook) : ICommand
{
    public string Name => "book delete";

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (args.Length < 1 || !int.TryParse(args[0], out var id))
            return CommandErrors.Usage("book delete <id> [--force]");

        try
        {
            var book = await getBook.ExecuteAsync(id, cancellationToken);
            if (book is null)
                return CommandErrors.Fail($"Book with ID {id} not found.");

            if (!args.Contains("--force"))
            {
                Console.Write($"Delete '{book.Title}' (ID {id})? [y/N] ");
                if (!string.Equals(Console.ReadLine(), "y", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Aborted.");
                    return 0;
                }
            }

            await deleteBook.ExecuteAsync(id, cancellationToken);
            Console.WriteLine($"Book '{book.Title}' (ID {id}) deleted.");
            return 0;
        }
        catch (Exception ex)
        {
            return CommandErrors.System(ex);
        }
    }
}
