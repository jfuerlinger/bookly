using System.Text;

namespace Bookly.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        // Windows terminals otherwise turn umlauts and table borders into question marks.
        Console.OutputEncoding = Encoding.UTF8;

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        return await new CliApp(new CliEnvironment()).RunAsync(args, cancellation.Token);
    }
}
