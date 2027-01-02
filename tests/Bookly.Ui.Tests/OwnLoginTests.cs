using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using Bookly.Contracts;
using Bookly.Ui.Security.OwnLogin;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Bookly.Ui.Tests;

/// <summary>Login with Google and the access of programs, with a stand-in for Google and for the API.</summary>
public sealed class OwnLoginTests : IDisposable
{
    private const string Origin = "https://bookly.example.com";
    private const string Loopback = "http://127.0.0.1:5123/callback";

    private readonly Factory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("/")]
    [InlineData("/hilfe")]
    [InlineData("/export")]
    [InlineData("/covers/1")]
    public async Task Page_LeadsToTheLogin_AndBack(string path)
    {
        using var browser = Browser();

        var answer = await browser.GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal($"{Origin}/anmelden?zurueck={Uri.EscapeDataString(path)}", answer.Headers.Location!.ToString());
        var page = await browser.GetStringAsync(answer.Headers.Location, Ct);
        Assert.Contains("Mit Google anmelden", page);
        Assert.Contains($"zurueck={Uri.EscapeDataString(path)}", page);
    }

    [Fact]
    public async Task LoginPage_ShowsItsFiles_AndNoOthers()
    {
        using var browser = Browser();
        var page = await browser.GetStringAsync("/anmelden", Ct);

        var files = Regex.Matches(page, "(?:src=\"/?|href=\"/|url\\('/)([^\"']+\\.(?:svg|woff2))").Select(m => m.Groups[1].Value).Distinct().ToList();

        Assert.Equal(2, files.Count);
        foreach (var file in files)
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync($"/{file}", Ct)).StatusCode);
        foreach (var file in new[] { "app.css", "scanner.js", "manifest.webmanifest" })
            Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync($"/{file}", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("/api/library/books", "")]
    [InlineData("/mcp", "/mcp")]
    public async Task Program_LearnsWhereToSignIn(string path, string resource)
    {
        using var client = Browser();

        var answer = await client.GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        var address = $"{Origin}/.well-known/oauth-protected-resource{resource}";
        Assert.Contains($"resource_metadata=\"{address}\"", answer.Headers.WwwAuthenticate.ToString());
        var metadata = await client.GetFromJsonAsync<JsonElement>(address, Ct);
        Assert.Equal(Origin + resource, metadata.GetProperty("resource").GetString());
        Assert.Equal(Origin + "/", metadata.GetProperty("authorization_servers")[0].GetString());

        var server = await client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server", Ct);
        Assert.Equal($"{Origin}/oauth/register", server.GetProperty("registration_endpoint").GetString());
        Assert.Equal($"{Origin}/oauth/authorize", server.GetProperty("authorization_endpoint").GetString());
        Assert.Equal(["S256"], server.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["none"], server.GetProperty("token_endpoint_auth_methods_supported").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task GoogleLogin_OpensTheOwnLibrary_UntilSignedOut()
    {
        using var browser = Browser();

        Assert.Equal("/hilfe", (await SignInAsync(browser, "Anna@Example.com", "/hilfe")).ToString());

        await browser.GetAsync("/api/library/books", Ct);
        var call = Assert.Single(_factory.Api.Calls);
        Assert.Equal("anna@example.com", UserHeader.Decode(call.User!));
        Assert.InRange(long.Parse(call.SignedInAt!), DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        await browser.GetAsync("/abmelden", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/library/books", Ct)).StatusCode);
    }

    [Fact]
    public async Task AppleLogin_OpensTheOwnLibrary_AndEndsWithTheAccount()
    {
        _factory.WithApple = true;
        using var browser = Browser();
        var page = await browser.GetStringAsync("/anmelden", Ct);
        Assert.Contains("Mit Apple anmelden", page);
        Assert.Contains("Mit Google anmelden", page);

        Assert.Equal("/hilfe", (await SignInWithAppleAsync(browser, "abc@privaterelay.appleid.com", "/hilfe")).ToString());

        var login = Assert.Single(_factory.Apple.Forms);
        Assert.Equal("authorization_code", login["grant_type"]);
        var secret = new JsonWebToken(login["client_secret"]);
        Assert.Equal(("TEAM123456", "KEY1234567", "com.example.login", "ES256"), (secret.Issuer, secret.Kid, secret.Subject, secret.Alg));
        Assert.Equal(["https://appleid.apple.com"], secret.Audiences);

        await browser.GetAsync("/api/library/books", Ct);
        Assert.Equal("abc@privaterelay.appleid.com", UserHeader.Decode(Assert.Single(_factory.Api.Calls).User!));

        // An account that still exists keeps its permission
        await browser.DeleteAsync("/api/library/account", Ct);
        Assert.Single(_factory.Apple.Forms);

        _factory.Api.Status = HttpStatusCode.NoContent;
        await browser.DeleteAsync("/api/library/account", Ct);
        await browser.DeleteAsync("/api/library/account", Ct);
        Assert.Equal(2, _factory.Apple.Forms.Count);
        Assert.Equal(("refresh", "refresh_token"), (_factory.Apple.Forms[1]["token"], _factory.Apple.Forms[1]["token_type_hint"]));
    }

    [Fact]
    public async Task AppleLogin_IsOnlyOfferedWhenConfigured()
    {
        using var browser = Browser();

        Assert.DoesNotContain("Apple", await browser.GetStringAsync("/anmelden", Ct));
        Assert.NotEqual("appleid.apple.com", (await browser.GetAsync("/anmelden/apple", Ct)).Headers.Location?.Host);
    }

    [Fact]
    public void HalfAConfigurationForApple_IsAMistake() =>
        Assert.Throws<InvalidOperationException>(() => new OwnLoginOptions { AppleClientId = "x" }.HasApple);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LegalPages_AreOpenToEverybody(bool withApple)
    {
        _factory.WithApple = withApple;
        using var browser = Browser();

        foreach (var path in new[] { "/datenschutz", "/nutzungsbedingungen", "/kontakt", "/impressum" })
        {
            var page = await browser.GetStringAsync(path, Ct);
            Assert.Contains("anna@example.com", page);
            Assert.DoesNotContain("{", Regex.Replace(page, "<style>.*?</style>", "", RegexOptions.Singleline));
        }
        Assert.Equal(withApple, (await browser.GetStringAsync("/datenschutz", Ct)).Contains("Apple"));
    }

    [Fact]
    public async Task UnconfirmedAddress_IsRefused()
    {
        using var browser = Browser();

        Assert.Equal("/anmelden?fehler=1", (await SignInAsync(browser, "anna@example.com", "/", verified: false)).ToString());
        Assert.Contains("role=\"alert\"", await browser.GetStringAsync("/anmelden?fehler=1", Ct));

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/library/books", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("/buch/1?a=b", "/buch/1?a=b")]
    [InlineData("https://evil.example.com", "/")]
    [InlineData("//evil.example.com", "/")]
    [InlineData("/\\evil.example.com", "/")]
    [InlineData("/\t/evil.example.com", "/")]
    [InlineData(null, "/")]
    public void AfterLogin_OnlyOwnPages(string? wanted, string expected) =>
        Assert.Equal(expected, LoginPages.LocalOrHome(wanted));

    [Fact]
    public async Task Program_GetsAccess_AfterConsent_AndKeepsIt()
    {
        using var browser = Browser();
        await SignInAsync(browser, "anna@example.com", "/");
        var (clientId, verifier, address) = await StartAsync(browser, Loopback, "Mein <b>Programm</b>");

        var consent = await browser.GetAsync(address, Ct);
        var page = await consent.Content.ReadAsStringAsync(Ct);
        Assert.Contains("<strong>Mein &lt;b&gt;Programm&lt;/b&gt;</strong>", page);
        Assert.Contains("<b>Mein &lt;b&gt;Programm&lt;/b&gt;</b>", page);
        Assert.Contains("form-action 'self' http://127.0.0.1:5123", string.Join("", consent.Headers.GetValues("Content-Security-Policy")));
        Assert.Contains("img-src 'self'; font-src 'self'", string.Join("", consent.Headers.GetValues("Content-Security-Policy")));
        var code = Query(await DecideAsync(browser, page, "erlauben"), Loopback, "code")!;

        using var program = Browser();
        var tokens = await TokenAsync(program, clientId, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Loopback, ["code_verifier"] = verifier });
        await CallAsync(program, tokens.Access);
        Assert.Equal("anna@example.com", UserHeader.Decode(Assert.Single(_factory.Api.Calls).User!));
        Assert.NotNull(_factory.Api.Calls[0].SignedInAt);

        var renewed = await TokenAsync(program, clientId, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = tokens.Refresh });
        Assert.Equal(HttpStatusCode.NotFound, await CallAsync(program, renewed.Access));

        // The app gets the covers with the same token
        Assert.Equal(HttpStatusCode.NotFound, await CallAsync(program, renewed.Access, "/covers/1?v=a"));
        Assert.Equal("anna@example.com", UserHeader.Decode(_factory.Api.Calls[^1].User!));

        await program.PostAsync("/oauth/revoke", new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = renewed.Access, ["client_id"] = clientId }), Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(program, renewed.Access));
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(program, "made-up"));
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(program, "made-up", "/covers/1?v=a"));

        // A code works only once, and trying again ends the access that came from it
        var again = await program.PostAsync("/oauth/token", Form(clientId, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Loopback, ["code_verifier"] = verifier }), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Program_WithoutConsent_GetsNothing()
    {
        using var browser = Browser();
        var (_, _, address) = await StartAsync(browser, Loopback, "Programm");

        // Not signed in yet: first the login, then back to the question
        var login = (await browser.GetAsync(address, Ct)).Headers.Location!;
        Assert.StartsWith("/anmelden?zurueck=%2Foauth%2Fauthorize", login.ToString());
        await SignInAsync(browser, "anna@example.com", "/");

        var page = await browser.GetStringAsync(address, Ct);
        Assert.Equal("access_denied", Query(await DecideAsync(browser, page, "ablehnen"), Loopback, "error"));

        // A foreign website cannot press the button, because it does not know the token of the form
        var forged = await DecideAsync(browser, Regex.Replace(page, "name=\"__RequestVerificationToken\" value=\"[^\"]+", "name=\"x\" value=\""), "erlauben");
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
    }

    [Fact]
    public async Task Program_CannotRedirectElsewhere_OrSkipPkce()
    {
        using var browser = Browser();
        await SignInAsync(browser, "anna@example.com", "/");
        var (_, _, address) = await StartAsync(browser, Loopback, "Programm");

        foreach (var wrong in new[]
                 {
                     address.Replace("5123", "5124"),
                     Regex.Replace(address, "&code_challenge=[^&]+&code_challenge_method=S256", ""),
                     address.Replace("S256", "plain"),
                 })
        {
            var answer = await browser.GetAsync(wrong, Ct);
            var body = await answer.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("Zugriff erlauben", body);
            Assert.DoesNotContain("code=", answer.Headers.Location?.ToString() ?? "");
        }
    }

    [Theory]
    [InlineData("https://claude.ai/api/mcp/auth_callback", true)]
    [InlineData("http://localhost:5000/callback", true)]
    [InlineData("io.github.jfuerlinger.bookly:/oauth/callback", true)]
    [InlineData("http://example.com/callback", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("https://example.com/#x", false)]
    [InlineData("/callback", false)]
    public async Task Registration_AcceptsOnlySafeAddresses(string redirect, bool allowed)
    {
        using var client = Browser();

        var answer = await client.PostAsJsonAsync("/oauth/register", new { client_name = "Test", redirect_uris = new[] { redirect } }, Ct);

        Assert.Equal(allowed ? HttpStatusCode.Created : HttpStatusCode.BadRequest, answer.StatusCode);
    }

    [Fact]
    public async Task Registration_IsLimited()
    {
        using var client = Browser();
        HttpStatusCode status;
        var calls = 0;
        do
        {
            status = (await client.PostAsJsonAsync("/oauth/register", new { redirect_uris = new[] { Loopback } }, Ct)).StatusCode;
        } while (status == HttpStatusCode.Created && ++calls < 100);

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
    }

    [Fact]
    public async Task Cleanup_KeepsOnlyProgramsInUse()
    {
        using var browser = Browser();
        await SignInAsync(browser, "anna@example.com", "/");
        var (_, _, used) = await StartAsync(browser, Loopback, "In Gebrauch");
        var (_, _, unused) = await StartAsync(browser, Loopback, "Vergessen");
        await DecideAsync(browser, await browser.GetStringAsync(used, Ct), "erlauben");

        await using (var scope = _factory.Services.CreateAsyncScope())
            await OAuthCleanup.CleanAsync(scope.ServiceProvider, DateTimeOffset.UtcNow.AddDays(3), Ct);

        Assert.Contains("Zugriff erlauben", await (await browser.GetAsync(used, Ct)).Content.ReadAsStringAsync(Ct));
        Assert.DoesNotContain("Zugriff erlauben", await (await browser.GetAsync(unused, Ct)).Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Demo_OpensWithoutLogin_AndNeverActsAsAUser()
    {
        using var browser = Browser();

        Assert.Equal("/", (await browser.GetAsync("/demo", Ct)).Headers.Location!.ToString());

        Assert.Contains("_framework/blazor.web", await browser.GetStringAsync("/", Ct));
        await browser.GetAsync("/api/library/books", Ct);
        await browser.GetAsync("/covers/1", Ct);
        Assert.Equal(2, _factory.Api.Calls.Count);
        Assert.All(_factory.Api.Calls, c => Assert.Equal((null, null), (c.User, c.SignedInAt)));
        var visitor = _factory.Api.Calls[0].Demo;
        Assert.True(Guid.TryParseExact(visitor, "N", out _));
        Assert.Equal(visitor, _factory.Api.Calls[1].Demo);

        // Somebody else, or the same person starting again, gets a library of their own
        await browser.GetAsync("/demo", Ct);
        await browser.GetAsync("/api/library/books", Ct);
        Assert.NotEqual(visitor, _factory.Api.Calls[^1].Demo);

        await browser.GetAsync("/abmelden", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/library/books", Ct)).StatusCode);
    }

    [Fact]
    public async Task Demo_GivesProgramsOnlyItsSamples()
    {
        using var browser = Browser();
        var (clientId, verifier, address) = await StartAsync(browser, Loopback, "Programm");

        // From the program to the login page, from there into the demo and back to the question
        var login = await browser.GetStringAsync((await browser.GetAsync(address, Ct)).Headers.Location, Ct);
        var demo = WebUtility.HtmlDecode(Regex.Match(login, "href=\"(demo[^\"]*)\"").Groups[1].Value);
        Assert.Equal(address, Uri.UnescapeDataString((await browser.GetAsync($"/{demo}", Ct)).Headers.Location!.ToString()),
            (a, b) => Uri.UnescapeDataString(a!) == b);
        var page = await browser.GetStringAsync(address, Ct);
        Assert.Contains("auf deine Demo zugreifen", page);
        Assert.Contains("href=\"/anmelden?zurueck=", page);
        var code = Query(await DecideAsync(browser, page, "erlauben"), Loopback, "code")!;

        using var program = Browser();
        var tokens = await TokenAsync(program, clientId, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Loopback, ["code_verifier"] = verifier });
        var renewed = await TokenAsync(program, clientId, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = tokens.Refresh });
        await CallAsync(program, renewed.Access);
        await CallAsync(program, renewed.Access, "/covers/1?v=a");
        await browser.GetAsync("/api/library/books", Ct);

        // The same samples as in the browser, and never a user
        Assert.Equal(3, _factory.Api.Calls.Count);
        Assert.NotNull(_factory.Api.Calls[0].Demo);
        Assert.Single(_factory.Api.Calls.Distinct());
        Assert.Null(_factory.Api.Calls[0].User);
    }

    [Theory]
    [InlineData("/hilfe", "/hilfe")]
    [InlineData("//evil.example.com", "/")]
    public async Task Demo_LeadsOnlyToOwnPages(string wanted, string expected)
    {
        using var browser = Browser();

        Assert.Equal(expected, (await browser.GetAsync($"/demo?zurueck={Uri.EscapeDataString(wanted)}", Ct)).Headers.Location!.ToString());
    }

    [Fact]
    public async Task Demo_KeepsAnExistingLogin()
    {
        using var browser = Browser();
        await SignInAsync(browser, "anna@example.com", "/");

        await browser.GetAsync("/demo", Ct);

        await browser.GetAsync("/api/library/books", Ct);
        Assert.Equal(("anna@example.com", null), (UserHeader.Decode(_factory.Api.Calls[^1].User!), _factory.Api.Calls[^1].Demo));
    }

    [Fact]
    public async Task Demo_CanBeSwitchedOff()
    {
        using var factory = _factory.WithWebHostBuilder(b => b.UseSetting("Login:Demo", "false"));
        using var browser = factory.CreateClient(new() { BaseAddress = new Uri(Origin), AllowAutoRedirect = false });

        Assert.DoesNotContain("Ohne Anmeldung", await browser.GetStringAsync("/anmelden", Ct));
        Assert.StartsWith($"{Origin}/anmelden", (await browser.GetAsync("/demo", Ct)).Headers.Location?.ToString() ?? $"{Origin}/anmelden");
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/library/books", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("1.0.0+0123456789abcdef", "0123456")]
    [InlineData("1.0.0", null)]
    [InlineData("1.0.0+", null)]
    [InlineData(null, null)]
    public void Revision_IsShort(string? version, string? expected) => Assert.Equal(expected, AppVersion.Short(version));

    private HttpClient Browser() => _factory.CreateClient(new() { BaseAddress = new Uri(Origin), AllowAutoRedirect = false });

    /// <returns>Where the person ends up.</returns>
    private async Task<Uri> SignInAsync(HttpClient browser, string email, string back, bool verified = true)
    {
        var google = (await browser.GetAsync($"/anmelden/google?zurueck={Uri.EscapeDataString(back)}", Ct)).Headers.Location!;
        var query = HttpUtility.ParseQueryString(google.Query);
        Assert.Equal($"{Origin}/signin-google", query["redirect_uri"]);
        _factory.Google.Answer = (email, verified, query["nonce"]!);
        return (await browser.GetAsync($"/signin-google?code=abc&state={Uri.EscapeDataString(query["state"]!)}", Ct)).Headers.Location!;
    }

    private async Task<Uri> SignInWithAppleAsync(HttpClient browser, string email, string back)
    {
        var start = await browser.GetAsync($"/anmelden/apple?zurueck={Uri.EscapeDataString(back)}", Ct);
        var query = HttpUtility.ParseQueryString(start.Headers.Location!.Query);
        Assert.Equal(("form_post", "openid email", $"{Origin}/signin-apple"), (query["response_mode"], query["scope"], query["redirect_uri"]));
        // Browsers send these cookies along with a form from another website only like this
        Assert.All(start.Headers.GetValues("Set-Cookie"), cookie => Assert.Contains("samesite=none", cookie));
        _factory.Apple.Answer = (email, true, query["nonce"]!);
        var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["code"] = "abc", ["state"] = query["state"]! });
        return (await browser.PostAsync("/signin-apple", form, Ct)).Headers.Location!;
    }

    private static async Task<(string ClientId, string Verifier, string Address)> StartAsync(HttpClient client, string redirect, string name)
    {
        var registered = await client.PostAsJsonAsync("/oauth/register", new { client_name = name, redirect_uris = new[] { redirect } }, Ct);
        var clientId = (await registered.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("client_id").GetString()!;
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return (clientId, verifier,
            $"/oauth/authorize?response_type=code&client_id={clientId}&redirect_uri={Uri.EscapeDataString(redirect)}"
            + $"&code_challenge={challenge}&code_challenge_method=S256&state=xyz&resource={Uri.EscapeDataString(Origin + "/mcp")}&scope=anything");
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient browser, string page, string decision)
    {
        var fields = Regex.Matches(page, "<input type=\"hidden\" name=\"([^\"]*)\" value=\"([^\"]*)\">")
            .Select(m => KeyValuePair.Create(WebUtility.HtmlDecode(m.Groups[1].Value), WebUtility.HtmlDecode(m.Groups[2].Value)))
            .Append(KeyValuePair.Create("entscheidung", decision));
        return browser.PostAsync("/oauth/authorize", new FormUrlEncodedContent(fields), Ct);
    }

    private static string? Query(HttpResponseMessage answer, string redirect, string name)
    {
        Assert.NotNull(answer.Headers.Location);
        Assert.StartsWith(redirect, answer.Headers.Location.ToString());
        var query = HttpUtility.ParseQueryString(answer.Headers.Location.Query);
        Assert.Equal("xyz", query["state"]);
        return query[name];
    }

    private static FormUrlEncodedContent Form(string clientId, Dictionary<string, string> fields) =>
        new(fields.Append(KeyValuePair.Create("client_id", clientId)));

    private static async Task<(string Access, string Refresh)> TokenAsync(HttpClient client, string clientId, Dictionary<string, string> fields)
    {
        var answer = await client.PostAsync("/oauth/token", Form(clientId, fields), Ct);
        Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync(Ct));
        var json = await answer.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (json.GetProperty("access_token").GetString()!, json.GetProperty("refresh_token").GetString()!);
    }

    private static async Task<HttpStatusCode> CallAsync(HttpClient client, string token, string path = "/api/library/books")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await client.SendAsync(request, Ct)).StatusCode;
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string _keys = Directory.CreateTempSubdirectory("bookly-test").FullName;

        public ApiStub Api { get; } = new();
        public ProviderStub Google { get; } = new("https://accounts.google.com", "client");
        public ProviderStub Apple { get; } = new("https://appleid.apple.com", "com.example.login");
        public bool WithApple { get; set; }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Login:PublicUrl", Origin);
            builder.UseSetting("Login:GoogleClientId", "client");
            builder.UseSetting("Login:GoogleClientSecret", "secret");
            builder.UseSetting("Legal:Name", "Anna Beispiel");
            builder.UseSetting("Legal:Place", "Linz");
            builder.UseSetting("Legal:Email", "anna@example.com");
            if (WithApple)
            {
                using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                builder.UseSetting("Login:AppleClientId", "com.example.login");
                builder.UseSetting("Login:AppleTeamId", "TEAM123456");
                builder.UseSetting("Login:AppleKeyId", "KEY1234567");
                builder.UseSetting("Login:ApplePrivateKey", key.ExportPkcs8PrivateKeyPem().Replace("\n", "\\n"));
            }
            builder.UseSetting("DataProtection:KeyPath", _keys);
            builder.UseSetting("ApiBaseUrl", "http://api");
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient(LibraryGateway.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Api);
                services.AddHttpClient(nameof(LibraryClient)).ConfigurePrimaryHttpMessageHandler(() => Api);
                services.AddHttpClient(nameof(ApplePermissions)).ConfigurePrimaryHttpMessageHandler(() => Apple);
                foreach (var (scheme, stub) in new[] { (OpenIdConnectDefaults.AuthenticationScheme, Google), (AppleLogin.Scheme, Apple) })
                {
                    services.PostConfigure<OpenIdConnectOptions>(scheme, o =>
                    {
                        o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(stub.Configuration);
                        o.Backchannel = new HttpClient(stub);
                    });
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_keys))
                Directory.Delete(_keys, recursive: true);
        }
    }

    private sealed class ApiStub : HttpMessageHandler
    {
        public List<(string? User, string? SignedInAt, string? Demo)> Calls { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.NotFound;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((Header(UserHeader.Name), Header(UserHeader.SignedInAt), Header(UserHeader.Demo)));
            return Task.FromResult(new HttpResponseMessage(Status));

            string? Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.Single() : null;
        }
    }

    /// <summary>Google or Apple.</summary>
    private sealed class ProviderStub(string issuer, string clientId) : HttpMessageHandler
    {
        private readonly RsaSecurityKey _key = new(RSA.Create(2048));

        public (string Email, bool Verified, string Nonce) Answer { get; set; }
        public List<Dictionary<string, string>> Forms { get; } = [];

        public OpenIdConnectConfiguration Configuration
        {
            get
            {
                var configuration = new OpenIdConnectConfiguration
                {
                    Issuer = issuer, AuthorizationEndpoint = $"{issuer}/auth", TokenEndpoint = $"{issuer}/token",
                };
                configuration.SigningKeys.Add(_key);
                return configuration;
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(cancellationToken));
            Forms.Add(form.AllKeys.ToDictionary(k => k!, k => form[k]!));
            return new HttpResponseMessage
            {
                Content = JsonContent.Create(new
                {
                    access_token = "x",
                    refresh_token = "refresh",
                    token_type = "Bearer",
                    id_token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
                    {
                        Issuer = issuer,
                        Audience = clientId,
                        Expires = DateTime.UtcNow.AddMinutes(5),
                        Claims = new Dictionary<string, object>
                        {
                            ["sub"] = "1", ["email"] = Answer.Email, ["email_verified"] = Answer.Verified, ["nonce"] = Answer.Nonce,
                        },
                        SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256),
                    }),
                }),
            };
        }
    }
}
