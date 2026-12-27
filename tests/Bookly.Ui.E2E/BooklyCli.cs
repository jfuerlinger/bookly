using System.Diagnostics;
using System.Text;

namespace Bookly.Ui.E2E;

/// <summary>Starts the built CLI as its own process, like a person in a terminal.</summary>
internal static class BooklyCli
{
    public static async Task<(int ExitCode, string Output, string Error)> RunAsync(string server, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "bookly.dll"), .. args])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            Environment = { ["BOOKLY_SERVER"] = server },
        };
        // Must not use the login or key of the person who runs the tests
        start.Environment["BOOKLY_CONFIG_DIR"] = Path.Combine(AppContext.BaseDirectory, "cli-profile");
        start.Environment.Remove("BOOKLY_API_KEY");

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }
}
