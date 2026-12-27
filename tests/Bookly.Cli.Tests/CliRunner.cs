namespace Bookly.Cli.Tests;

internal sealed record CliRun(int ExitCode, string Out, string Error);

/// <summary>Runs the CLI in-process with its own empty profile.</summary>
internal sealed class CliRunner(Func<HttpMessageHandler>? transport = null) : IDisposable
{
    public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("bookly-cli-").FullName;
    public Dictionary<string, string> Variables { get; } = [];
    public Action<Uri> OpenBrowser { get; set; } = _ => throw new InvalidOperationException("No login expected.");

    public Task<CliRun> RunAsync(params string[] args) => RunWithInputAsync("", args);

    public async Task<CliRun> RunWithInputAsync(string input, params string[] args)
    {
        var (output, error) = (new StringWriter(), new StringWriter());
        var environment = new CliEnvironment
        {
            In = new StringReader(input),
            Out = output,
            Error = error,
            Variable = name => name == "BOOKLY_CONFIG_DIR" ? Directory : Variables.GetValueOrDefault(name),
            OpenBrowser = uri => OpenBrowser(uri),
        };
        if (transport is not null)
            environment = environment with { CreateTransport = transport };

        var exitCode = await new CliApp(environment).RunAsync(args, TestContext.Current.CancellationToken);
        return new CliRun(exitCode, output.ToString().Trim(), error.ToString().Trim());
    }

    public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
}
