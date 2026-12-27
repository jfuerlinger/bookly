namespace Bookly.Cli;

internal static class ExitCode
{
    public const int Success = 0;
    /// <summary>Eingabefehler, nicht gefunden, bereits vorhanden oder abgebrochen.</summary>
    public const int Rejected = 1;
    /// <summary>Server nicht erreichbar oder fehlerhaft.</summary>
    public const int Unavailable = 2;
    public const int NotSignedIn = 3;
}

internal sealed class CliException(string message, int exitCode = ExitCode.Rejected) : Exception(message)
{
    public int ExitCode { get; } = exitCode;
}
