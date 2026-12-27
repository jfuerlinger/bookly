using System.Diagnostics;

namespace Bookly.Cli;

/// <summary>Everything outside the process, replaceable in tests.</summary>
internal sealed record CliEnvironment
{
    public TextReader In { get; init; } = Console.In;
    public TextWriter Out { get; init; } = Console.Out;
    public TextWriter Error { get; init; } = Console.Error;
    public Func<string, string?> Variable { get; init; } = Environment.GetEnvironmentVariable;

    // Redirects must not be followed: a login page would look like a successful answer.
    public Func<HttpMessageHandler> CreateTransport { get; init; } =
        () => new SocketsHttpHandler { AllowAutoRedirect = false };

    public Action<Uri> OpenBrowser { get; init; } =
        address => Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose();

    public string ConfigDirectory =>
        Variable("BOOKLY_CONFIG_DIR")
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
            "bookly");
}
