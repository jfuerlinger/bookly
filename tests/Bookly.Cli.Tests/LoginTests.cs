using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Bookly.Cli.Tests;

/// <summary>The login against a small OAuth server that behaves like Cloudflare Access managed OAuth.</summary>
public sealed class LoginTests : IAsyncLifetime
{
    private readonly CliRunner _cli = new();
    private readonly FakeAccess _access = new();
    private readonly HttpClient _browser = new();

    public async ValueTask InitializeAsync()
    {
        await _access.StartAsync();
        _cli.OpenBrowser = address => _ = _browser.GetAsync(address);
    }

    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        _cli.Dispose();
        await _access.DisposeAsync();
    }

    private string SessionFile => Path.Combine(_cli.Directory, "session.json");

    [Fact]
    public async Task Login_ThenCommandsWork_UntilLogout()
    {
        var login = await _cli.RunAsync("login", _access.Address);
        Assert.True(login.ExitCode == 0, login.Error);
        Assert.Contains("Bücher im Besitz: 7", login.Out);
        Assert.DoesNotContain("access-", login.Out + login.Error);

        Assert.Equal(0, (await _cli.RunAsync("library", "stats")).ExitCode);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(SessionFile));

        Assert.Equal(0, (await _cli.RunAsync("logout")).ExitCode);
        Assert.Equal(3, (await _cli.RunAsync("library", "stats")).ExitCode);
    }

    [Fact]
    public async Task ExpiredToken_IsRenewedOnce_EvenForParallelCalls()
    {
        _access.Lifetime = 1;
        await _cli.RunAsync("login", _access.Address);
        var before = _access.Refreshes;
        _access.Lifetime = 900;

        var runs = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _cli.RunAsync("library", "stats")));

        Assert.All(runs, r => Assert.True(r.ExitCode == 0, r.Error));
        Assert.Equal(before + 1, _access.Refreshes);
    }

    [Fact]
    public async Task RevokedToken_IsRenewed_AndEndedSessionAsksForLogin()
    {
        await _cli.RunAsync("login", _access.Address);

        _access.RevokeAccessToken();
        Assert.Equal(0, (await _cli.RunAsync("library", "stats")).ExitCode);

        _access.EndSession();
        var run = await _cli.RunAsync("library", "stats");
        Assert.Equal(3, run.ExitCode);
        Assert.Contains("abgelaufen", run.Error);
    }

    [Fact]
    public async Task Token_IsNeverSentToAnotherServer()
    {
        await _cli.RunAsync("login", _access.Address);
        await using var other = new FakeAccess();
        await other.StartAsync();
        _cli.Variables["BOOKLY_SERVER"] = other.Address;

        Assert.Equal(3, (await _cli.RunAsync("library", "stats")).ExitCode);
        Assert.Empty(other.SeenTokens);
    }

    [Fact]
    public async Task RedirectWithWrongState_IsIgnored()
    {
        _cli.OpenBrowser = address => _ = Task.Run(async () =>
        {
            var redirect = System.Web.HttpUtility.ParseQueryString(address.Query)["redirect_uri"];
            var forged = await _browser.GetAsync($"{redirect}?code=stolen&state=wrong");
            Assert.Equal(System.Net.HttpStatusCode.NotFound, forged.StatusCode);
            await _browser.GetAsync(address);
        });

        Assert.Equal(0, (await _cli.RunAsync("login", _access.Address)).ExitCode);
    }

    [Fact]
    public async Task DeniedLogin_IsReported_AndNothingIsStored()
    {
        _access.Deny = true;

        var run = await _cli.RunAsync("login", _access.Address);

        Assert.Equal(3, run.ExitCode);
        Assert.Contains("Kein Zugang", run.Error);
        Assert.False(File.Exists(SessionFile));
    }

    private sealed class FakeAccess : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly Lock _lock = new();
        private string? _challenge;
        private string? _accessToken;
        private string? _refreshToken;
        private int _issued;

        public FakeAccess()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            _app = builder.Build();

            _app.MapGet("/api/library/stats", (HttpContext context) =>
            {
                var header = context.Request.Headers.Authorization.ToString();
                if (header.Length > 0)
                    SeenTokens.Add(header);
                if (_accessToken is not null && header == $"Bearer {_accessToken}")
                    return Results.Json(new { ownedBooks = 7 });
                context.Response.Headers.WWWAuthenticate =
                    $"Bearer realm=\"OAuth\", resource_metadata=\"{Address}/.well-known/oauth-protected-resource\"";
                return Results.Unauthorized();
            });
            _app.MapGet("/.well-known/oauth-protected-resource", () =>
                Results.Json(new { resource = Address, authorization_servers = new[] { Address + "/team" } }));
            _app.MapGet("/.well-known/oauth-authorization-server/team", () => Results.Json(new
            {
                issuer = Address + "/team",
                authorization_endpoint = Address + "/authorize",
                token_endpoint = Address + "/token",
                registration_endpoint = Address + "/register",
            }));
            _app.MapPost("/register", async (HttpContext context) =>
            {
                var client = await JsonSerializer.DeserializeAsync<JsonElement>(context.Request.Body);
                return client.GetProperty("redirect_uris")[0].GetString()!.StartsWith("http://127.0.0.1:", StringComparison.Ordinal)
                    ? Results.Json(new { client_id = "client-1" }, statusCode: 201)
                    : Results.BadRequest();
            });
            _app.MapGet("/authorize", (string client_id, string redirect_uri, string code_challenge, string code_challenge_method, string state, string resource) =>
            {
                Assert.Equal(("client-1", "S256", Address), (client_id, code_challenge_method, resource));
                _challenge = code_challenge;
                return Results.Redirect(Deny
                    ? $"{redirect_uri}?error=access_denied&error_description=Kein+Zugang&state={state}"
                    : $"{redirect_uri}?code=code-1&state={state}");
            });
            _app.MapPost("/token", (HttpContext context) => IssueToken(context.Request.Form));
        }

        public string Address => _app.Urls.Single();
        public int Lifetime { get; set; } = 900;
        public bool Deny { get; set; }
        public int Refreshes { get; private set; }
        public List<string> SeenTokens { get; } = [];

        public Task StartAsync() => _app.StartAsync();
        public ValueTask DisposeAsync() => _app.DisposeAsync();
        public void RevokeAccessToken() => _accessToken = null;
        public void EndSession() => (_accessToken, _refreshToken) = (null, null);

        private IResult IssueToken(IFormCollection form)
        {
            lock (_lock)
            {
                var valid = form["client_id"] == "client-1" && form["grant_type"].ToString() switch
                {
                    "authorization_code" => form["code"] == "code-1" && _challenge ==
                        Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))),
                    "refresh_token" => _refreshToken is not null && form["refresh_token"] == _refreshToken,
                    _ => false,
                };
                if (!valid)
                    return Results.Json(new { error = "invalid_grant" }, statusCode: 400);

                if (form["grant_type"] == "refresh_token")
                    Refreshes++;
                _issued++;
                (_accessToken, _refreshToken) = ($"access-{_issued}", $"refresh-{_issued}");
                return Results.Json(new
                {
                    access_token = _accessToken,
                    refresh_token = _refreshToken,
                    expires_in = Lifetime,
                    token_type = "bearer",
                });
            }
        }
    }
}
