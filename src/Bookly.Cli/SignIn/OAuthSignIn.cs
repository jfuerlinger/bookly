using System.Buffers.Text;
using System.ComponentModel;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Bookly.Cli.SignIn;

/// <summary>
/// Signs in through the browser: the server names its login service (RFC 9728, RFC 8414), the CLI
/// registers itself there (RFC 7591) and exchanges a one-time code for tokens (PKCE).
/// Works with Cloudflare Access managed OAuth without any stored secret.
/// </summary>
internal sealed partial class OAuthSignIn(HttpClient http, CliEnvironment environment)
{
    private static readonly TimeSpan LoginTimeout = TimeSpan.FromMinutes(5);

    public async Task<Session> SignInAsync(Uri server, CancellationToken ct)
    {
        try
        {
            using var probe = await http.GetAsync(new Uri(server, "api/library/stats"), ct);
            if (probe.IsSuccessStatusCode)
                return new Session(server, null);
            if (probe.StatusCode != HttpStatusCode.Unauthorized)
                throw Failed($"Unter {server} antwortet kein Bookly mit Anmeldung ({(int)probe.StatusCode}).");

            RequireSecure(server);
            var resource = await GetAsync<ProtectedResource>(ResourceMetadataAddress(server, probe), ct);
            if (!Uri.TryCreate(resource.Resource, UriKind.Absolute, out var resourceUri)
                || !SameOrigin(resourceUri, server) || resource.AuthorizationServers is not [var issuer, ..])
                throw Failed("Der Server beschreibt seine Anmeldung nicht vollständig.");

            var service = await GetAsync<AuthorizationServer>(ServiceMetadataAddress(issuer), ct);
            RequireSecure(service.AuthorizationEndpoint);
            RequireSecure(service.TokenEndpoint);
            if (service.RegistrationEndpoint is null)
                throw Failed("Der Anmeldedienst lässt keine neuen Programme zu.");
            RequireSecure(service.RegistrationEndpoint);

            return new Session(server, await SignInAsync(service, resource.Resource, ct));
        }
        catch (Exception ex) when (
            ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw Failed($"Anmeldung bei {server} nicht möglich: {ex.Message}");
        }
    }

    private async Task<SessionToken> SignInAsync(AuthorizationServer service, string resource, CancellationToken ct)
    {
        using var listener = new LoopbackListener();
        var redirectUri = listener.RedirectUri;
        var clientId = await RegisterAsync(service.RegistrationEndpoint!, redirectUri, ct);
        var verifier = RandomText();
        var state = RandomText();

        var address = AppendQuery(service.AuthorizationEndpoint, new()
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["code_challenge"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["resource"] = resource,
        });
        environment.Error.WriteLine($"Bitte im Browser anmelden. Falls er nicht aufgeht, diese Adresse öffnen:\n{address}");
        try
        {
            environment.OpenBrowser(address);
        }
        catch (Exception ex) when (ex is Win32Exception or PlatformNotSupportedException)
        {
            // No browser here, the address is on the screen.
        }

        var code = await WaitForCodeAsync(listener, state, ct);
        using var response = await http.PostAsync(
            service.TokenEndpoint,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = redirectUri,
                ["client_id"] = clientId,
                ["code_verifier"] = verifier,
                ["resource"] = resource,
            }),
            ct);
        var token = await TokenResponse.ReadAsync(response, ct);
        return new SessionToken(
            clientId, service.TokenEndpoint, resource, token.AccessToken, token.RefreshToken, token.ExpiresAt);
    }

    private async Task<string> RegisterAsync(Uri endpoint, string redirectUri, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(
            endpoint,
            new Dictionary<string, object>
            {
                ["client_name"] = "Bookly CLI",
                ["redirect_uris"] = new[] { redirectUri },
                ["grant_types"] = new[] { "authorization_code", "refresh_token" },
                ["response_types"] = new[] { "code" },
                ["token_endpoint_auth_method"] = "none",
            },
            ct);
        if (!response.IsSuccessStatusCode)
            throw Failed($"Der Anmeldedienst hat die CLI nicht zugelassen ({(int)response.StatusCode}).");
        return (await ReadAsync<Registration>(response, ct)).ClientId;
    }

    private static async Task<string> WaitForCodeAsync(LoopbackListener listener, string state, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(LoginTimeout);
        try
        {
            var answer = await listener.WaitAsync(state, timeout.Token);
            return answer.GetValueOrDefault("code")
                ?? throw Failed($"Die Anmeldung wurde abgelehnt: {answer.GetValueOrDefault("error_description") ?? answer.GetValueOrDefault("error")}");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw Failed("Die Anmeldung hat zu lange gedauert. Bitte noch einmal versuchen.");
        }
    }

    private async Task<T> GetAsync<T>(Uri address, CancellationToken ct)
    {
        RequireSecure(address);
        using var response = await http.GetAsync(address, ct);
        if (!response.IsSuccessStatusCode)
            throw Failed($"Der Server beschreibt seine Anmeldung nicht ({address}: {(int)response.StatusCode}).");
        return await ReadAsync<T>(response, ct);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(ct) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw Failed("Der Anmeldedienst hat unerwartet geantwortet.");
        }
    }

    private static Uri ResourceMetadataAddress(Uri server, HttpResponseMessage unauthorized)
    {
        var header = string.Join(", ", unauthorized.Headers.WwwAuthenticate);
        var address = ResourceMetadata().Match(header) is { Success: true } match
            ? new Uri(server, match.Groups[1].Value)
            : new Uri(server, "/.well-known/oauth-protected-resource");
        return SameOrigin(address, server) ? address : throw Failed("Der Server verweist für die Anmeldung auf eine fremde Adresse.");
    }

    private static Uri ServiceMetadataAddress(Uri issuer) =>
        new(issuer, "/.well-known/oauth-authorization-server" + issuer.AbsolutePath.TrimEnd('/'));

    private static Uri AppendQuery(Uri address, Dictionary<string, string> parameters)
    {
        var query = string.Join("&", parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        return new Uri(address + (address.Query.Length == 0 ? "?" : "&") + query);
    }

    /// <summary>Codes and tokens must not travel unencrypted, except on this very device.</summary>
    private static void RequireSecure(Uri address)
    {
        if (address.Scheme != Uri.UriSchemeHttps && !(address.Scheme == Uri.UriSchemeHttp && address.IsLoopback))
            throw Failed($"Die Anmeldung braucht eine https-Adresse, nicht {address}");
    }

    private static bool SameOrigin(Uri a, Uri b) =>
        Uri.Compare(a, b, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private static string RandomText() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static CliException Failed(string message) => new(message, ExitCode.NotSignedIn);

    [GeneratedRegex("resource_metadata=\"?([^\",\\s]+)")]
    private static partial Regex ResourceMetadata();

    private sealed record ProtectedResource(
        [property: JsonPropertyName("resource")] string Resource,
        [property: JsonPropertyName("authorization_servers")] Uri[]? AuthorizationServers);

    private sealed record AuthorizationServer(
        [property: JsonRequired, JsonPropertyName("authorization_endpoint")] Uri AuthorizationEndpoint,
        [property: JsonRequired, JsonPropertyName("token_endpoint")] Uri TokenEndpoint,
        [property: JsonPropertyName("registration_endpoint")] Uri? RegistrationEndpoint);

    private sealed record Registration([property: JsonRequired, JsonPropertyName("client_id")] string ClientId);
}
