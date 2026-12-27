using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Bookly.Cli.SignIn;

/// <summary>
/// Receives the browser's redirect after the login. A plain socket, because HttpListener
/// can need administrator rights on Windows.
/// </summary>
internal sealed class LoopbackListener : IDisposable
{
    private const string CallbackPath = "/callback";
    private const int MaxRequestLineLength = 8192;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public LoopbackListener() => _listener.Start();

    public string RedirectUri => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}{CallbackPath}";

    /// <summary>Waits for the redirect that carries the expected state and returns its parameters.</summary>
    public async Task<Dictionary<string, string>> WaitAsync(string state, CancellationToken ct)
    {
        while (true)
        {
            using var client = await _listener.AcceptTcpClientAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(ReadTimeout);
            try
            {
                var stream = client.GetStream();
                var parameters = ParseCallback(await ReadRequestLineAsync(stream, timeout.Token));
                // Anything else, like a favicon request or a forged redirect, must not end the login.
                var expected = parameters?.GetValueOrDefault("state") == state;
                await RespondAsync(stream, expected, timeout.Token);
                if (expected)
                    return parameters!;
            }
            catch (Exception ex) when (
                ex is IOException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                // Browsers open spare connections that they never use.
            }
        }
    }

    public void Dispose() => _listener.Dispose();

    private static async Task<string> ReadRequestLineAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[MaxRequestLineLength];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), ct);
            if (read == 0)
                break;
            length += read;
            var end = buffer.AsSpan(0, length).IndexOf((byte)'\r');
            if (end >= 0)
                return Encoding.ASCII.GetString(buffer, 0, end);
        }
        return "";
    }

    private static Dictionary<string, string>? ParseCallback(string requestLine)
    {
        if (requestLine.Split(' ') is not ["GET", var target, _])
            return null;
        var parts = target.Split('?', 2);
        if (parts is not [CallbackPath, var query])
            return null;

        var parameters = new Dictionary<string, string>();
        foreach (var pair in query.Split('&'))
        {
            var separator = pair.IndexOf('=');
            if (separator > 0)
                parameters[pair[..separator]] = Uri.UnescapeDataString(pair[(separator + 1)..].Replace('+', ' '));
        }
        return parameters;
    }

    private static async Task RespondAsync(NetworkStream stream, bool expected, CancellationToken ct)
    {
        var body = expected
            ? "Fertig. Du kannst dieses Fenster schließen und im Terminal weitermachen."
            : "Hier gibt es nichts.";
        var bytes = Encoding.UTF8.GetBytes(body);
        var head = $"HTTP/1.1 {(expected ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/plain; charset=utf-8\r\n"
            + $"Content-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
        await stream.WriteAsync(bytes, ct);
    }
}
