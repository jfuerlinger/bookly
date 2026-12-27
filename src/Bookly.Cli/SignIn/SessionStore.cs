using System.Text.Json;

namespace Bookly.Cli.SignIn;

/// <summary>Where and as whom this device is signed in. Token is null for servers without a login.</summary>
internal sealed record Session(Uri Server, SessionToken? Token);

internal sealed record SessionToken(
    string ClientId, Uri TokenEndpoint, string Resource, string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt);

/// <summary>Keeps the session in the user's profile, readable only by that user.</summary>
internal sealed class SessionStore(string directory)
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

    private readonly string _path = Path.Combine(directory, "session.json");

    public Session? Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Session>(File.ReadAllText(_path));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return null;
        }
    }

    public void Save(Session session)
    {
        CreateDirectory();
        // Write aside and move, so that another process never reads half a file.
        var temporary = $"{_path}.{Environment.ProcessId}.tmp";
        using (var stream = new FileStream(temporary, PrivateFile(FileMode.Create)))
            JsonSerializer.Serialize(stream, session);
        File.Move(temporary, _path, overwrite: true);
    }

    public void Delete()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    /// <summary>A refresh token works only once, so CLI and MCP server must not renew at the same time.</summary>
    public async Task<IDisposable> LockAsync(CancellationToken ct)
    {
        CreateDirectory();
        var deadline = DateTimeOffset.UtcNow + LockTimeout;
        while (true)
        {
            try
            {
                return new FileStream(_path + ".lock", PrivateFile(FileMode.OpenOrCreate));
            }
            catch (IOException) when (DateTimeOffset.UtcNow < deadline)
            {
                await Task.Delay(100, ct);
            }
        }
    }

    private void CreateDirectory()
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(directory);
        else
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static FileStreamOptions PrivateFile(FileMode mode)
    {
        var options = new FileStreamOptions { Mode = mode, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return options;
    }
}
