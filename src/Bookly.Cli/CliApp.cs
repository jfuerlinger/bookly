using System.Reflection;
using Bookly.Cli.SignIn;
using Bookly.Client;
using Bookly.Client.Verbs;
using Bookly.Contracts;
using Bookly.Mcp;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Server;

namespace Bookly.Cli;

internal sealed class CliApp(CliEnvironment environment)
{
    // An ISBN lookup asks slow external catalogs one after the other.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(100);

    private readonly SessionStore _sessions = new(environment.ConfigDirectory);

    public async Task<int> RunAsync(string[] args, CancellationToken ct = default)
    {
        try
        {
            return await DispatchAsync(args, ct);
        }
        catch (Exception ex) when (ex is CliException or VerbInputException)
        {
            environment.Error.WriteLine(ex.Message);
            return (ex as CliException)?.ExitCode ?? ExitCode.Rejected;
        }
        catch (BooklyApiException ex)
        {
            environment.Error.WriteLine(
                ex.Error == BooklyApiError.NotSignedIn ? $"{ex.Message} Bitte zuerst: bookly login" : ex.Message);
            return ex.Error switch
            {
                BooklyApiError.NotSignedIn => ExitCode.NotSignedIn,
                BooklyApiError.Unavailable => ExitCode.Unavailable,
                _ => ExitCode.Rejected,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            environment.Error.WriteLine(ex.Message);
            return ExitCode.Rejected;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            environment.Error.WriteLine("Abgebrochen.");
            return ExitCode.Rejected;
        }
    }

    private async Task<int> DispatchAsync(string[] args, CancellationToken ct)
    {
        switch (args)
        {
            case [] or ["help" or "--help" or "-h", ..]:
                environment.Out.WriteLine(HelpText.Overview());
                return ExitCode.Success;
            case ["--version"]:
                environment.Out.WriteLine(
                    typeof(CliApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
                return ExitCode.Success;
            case ["login", .. var rest] when rest.Length <= 1:
                return await LoginAsync(rest.FirstOrDefault(), ct);
            case ["logout"]:
                _sessions.Delete();
                environment.Out.WriteLine("Die Anmeldung auf diesem Gerät ist gelöscht.");
                return ExitCode.Success;
            case ["mcp"]:
                await ServeMcpAsync(ct);
                return ExitCode.Success;
        }

        var verb = args.Length < 2 ? null : VerbCatalog.All.FirstOrDefault(v => v.Resource == args[0] && v.Action == args[1]);
        if (verb is null)
            throw new CliException($"Unbekannter Befehl: {string.Join(' ', args.Take(2))}. Übersicht: bookly help");
        if (args.Skip(2).Any(a => a is "--help" or "-h"))
        {
            environment.Out.WriteLine(HelpText.For(verb));
            return ExitCode.Success;
        }
        return await ExecuteAsync(verb, args[2..], ct);
    }

    private async Task<int> ExecuteAsync(Verb verb, string[] args, CancellationToken ct)
    {
        var line = CommandLine.Parse(verb, args);
        foreach (var parameter in verb.Parameters.Where(p => p.Kind == VerbValueKind.Json))
        {
            if (line.Values.TryGetValue(parameter.Name, out var paths))
                line.Values[parameter.Name] = [.. paths.Select(ReadDocument)];
        }
        var input = VerbInput.FromTexts(verb, line.Values, p => p.Positional ? $"<{p.OptionName}>" : $"--{p.OptionName}");

        using var http = CreateHttpClient();
        var api = new BooklyApi(http);

        if (verb.DescribeTargetAsync is { } describe && !line.Force)
        {
            environment.Error.Write($"{await describe(api, input, ct)} wirklich löschen? [j/N] ");
            if (environment.In.ReadLine()?.Trim().ToLowerInvariant() is not ("j" or "ja" or "y" or "yes"))
                throw new CliException("Nichts gelöscht.");
        }

        var result = await verb.ExecuteAsync(api, input, ct);
        if (result is ImageFile image)
        {
            var path = line.File ?? throw new CliException("Ein Bild braucht einen Dateinamen, z. B. --file cover.jpg");
            await File.WriteAllBytesAsync(path, image.Content, ct);
            return ExitCode.Success;
        }

        var output = ResultWriter.Format(result, line.Format);
        if (line.File is { } file)
            await File.WriteAllTextAsync(file, output + "\n", ct);
        else
            environment.Out.WriteLine(output);
        return ExitCode.Success;
    }

    private string ReadDocument(string path) => path == "-" ? environment.In.ReadToEnd() : File.ReadAllText(path);

    private async Task<int> LoginAsync(string? address, CancellationToken ct)
    {
        var server = ParseServer(address ?? environment.Variable("BOOKLY_SERVER") ?? _sessions.Load()?.Server.AbsoluteUri);
        using var http = new HttpClient(environment.CreateTransport()) { Timeout = RequestTimeout };
        var session = await new OAuthSignIn(http, environment).SignInAsync(server, ct);
        _sessions.Save(session);

        // Proves that the server really accepts the new session.
        using var client = CreateHttpClient();
        var books = await new BooklyApi(client).GetAsync<LibraryStatsDto>("stats", ct);
        environment.Out.WriteLine($"Angemeldet bei {server}. Bücher im Besitz: {books.OwnedBooks}");
        return ExitCode.Success;
    }

    private async Task ServeMcpAsync(CancellationToken ct)
    {
        using var http = CreateHttpClient();
        var api = new BooklyApi(http);
        var options = new McpServerOptions();
        BooklyMcpServer.Configure(options, _ => api);

        await using var transport = new StdioServerTransport("bookly", NullLoggerFactory.Instance);
        await using var server = McpServer.Create(transport, options, NullLoggerFactory.Instance);
        await server.RunAsync(ct);
    }

    private HttpClient CreateHttpClient()
    {
        var session = _sessions.Load();
        var server = ParseServer(environment.Variable("BOOKLY_SERVER") ?? session?.Server.AbsoluteUri);
        var transport = environment.CreateTransport();

        HttpClient http;
        if (environment.Variable("BOOKLY_API_KEY") is { Length: > 0 } key)
        {
            http = new HttpClient(transport);
            http.DefaultRequestHeaders.Add("X-Bookly-Key", key);
            if (environment.Variable("BOOKLY_USER") is { Length: > 0 } user)
                http.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode(user));
        }
        else
        {
            // The session belongs to one server; never show its token to another one.
            http = session?.Token is not null && session.Server == server
                ? new HttpClient(new SessionHandler(_sessions, transport))
                : new HttpClient(transport);
        }

        http.BaseAddress = server;
        http.Timeout = RequestTimeout;
        return http;
    }

    private static Uri ParseServer(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new CliException(
                "Kein Server bekannt. Bitte zuerst: bookly login https://adresse-von-bookly", ExitCode.NotSignedIn);
        }

        var text = address.Contains("://", StringComparison.Ordinal) ? address : $"https://{address}";
        return Uri.TryCreate(text.TrimEnd('/') + "/", UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            ? uri
            : throw new CliException($"Das ist keine gültige Adresse: {address}");
    }
}
