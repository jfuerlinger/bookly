using Bookly.Contracts;

namespace Bookly.Cli.Commands;

internal static class CommandErrors
{
    public static int Usage(string usage)
    {
        Console.Error.WriteLine($"Usage: bookly {usage}");
        return 1;
    }

    public static int Fail(string message)
    {
        Console.Error.WriteLine($"Error: {message}");
        return 1;
    }

    public static int InvalidStatus() =>
        Fail($"Unknown status. Use one of: {string.Join(", ", Enum.GetNames<ReadingStatus>())}.");

    public static int System(Exception ex)
    {
        Console.Error.WriteLine($"System error: {ex.Message}");
        return 2;
    }

    public static int Validation(IReadOnlyDictionary<string, string[]> errors) =>
        Fail(string.Join(" ", errors.Select(e => $"{e.Key}: {string.Join(" ", e.Value)}")));
}
