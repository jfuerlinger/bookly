using System.Net;
using System.Security.Cryptography;
using Bookly.Contracts;
using Bookly.Ui.Security;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Bookly.Ui.Tests;

public sealed class CloudflareAccessTests : IDisposable
{
    private const string Issuer = "https://team.example.com";
    private const string Audience = "bookly-aud";

    private static readonly RsaSecurityKey Key = new(RSA.Create(2048));
    private static readonly RsaSecurityKey OtherKey = new(RSA.Create(2048));

    private readonly UiFactory _factory = new(Issuer, Audience);

    public void Dispose() => _factory.Dispose();

    private static string Token(
        string issuer = Issuer, string audience = Audience, RsaSecurityKey? key = null, int validMinutes = 10,
        string? email = "reader@example.com") =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddHours(-1),
            Expires = DateTime.UtcNow.AddMinutes(validMinutes),
            Claims = email is null ? [] : new Dictionary<string, object> { ["email"] = email },
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256),
        });

    private async Task<HttpResponseMessage> GetAsync(string path, string? token, string header = CloudflareAccess.TokenHeader)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.TryAddWithoutValidation(header, token);
        return await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/stats")]
    [InlineData("/export")]
    [InlineData("/mcp")]
    [InlineData("/hilfe")]
    [InlineData("/hilfe/bilder/buch.png")]
    [InlineData("/api/library/books")]
    [InlineData("/_blazor/negotiate")]
    public async Task WithoutToken_IsRejected(string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(path, null)).StatusCode);

    [Fact]
    public async Task ValidToken_IsAccepted() =>
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/", Token())).StatusCode);

    public static TheoryData<string> BadTokens => new()
    {
        "garbage",
        Token(issuer: "https://other.example.com"),
        Token(audience: "other-app"),
        Token(key: OtherKey),
        Token(validMinutes: -30),
    };

    [Theory]
    [MemberData(nameof(BadTokens), DisableDiscoveryEnumeration = true)]
    public async Task ForgedForeignOrExpiredToken_IsRejected(string token) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/", token)).StatusCode);

    [Theory]
    [InlineData("/")]
    [InlineData("/api/library/books")]
    public async Task TokenOfAMachine_HasNoLibrary(string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(path, Token(email: null))).StatusCode);

    /// <summary>Whoever is signed in decides whose books are shown, never something the browser sends.</summary>
    [Theory]
    [InlineData("/api/library/books", LibraryGateway.HttpClientName)]
    [InlineData("/covers/1", nameof(LibraryClient))]
    [InlineData("/export", nameof(LibraryClient))]
    public async Task Api_IsAskedForTheSignedInUser(string path, string client)
    {
        var api = new RecordingApi();
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ApiBaseUrl", "http://api");
            builder.ConfigureServices(s => s.AddHttpClient(client).ConfigurePrimaryHttpMessageHandler(() => api));
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(CloudflareAccess.TokenHeader, Token(email: "jörg@example.com"));
        request.Headers.Add(UserHeader.Name, "victim@example.com");

        await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(["jörg@example.com"], api.Users.Select(UserHeader.Decode));
    }

    private sealed class RecordingApi : HttpMessageHandler
    {
        public List<string> Users { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Users.AddRange(request.Headers.GetValues(UserHeader.Name));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    [Fact]
    public async Task TokenInAuthorizationHeader_IsIgnored() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/", $"Bearer {Token()}", "Authorization")).StatusCode);

    [Fact]
    public async Task Health_IsPublic_AndHeadersAreSet()
    {
        var response = await GetAsync("/health", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task LegalPages_ArePublic()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Legal:Name", "Maria <Muster>");
            builder.UseSetting("Legal:Place", "Linz");
            builder.UseSetting("Legal:Email", "kontakt@example.com");
        });
        var client = factory.CreateClient();

        foreach (var path in new[] { "/impressum", "/datenschutz" })
        {
            var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
            var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal((HttpStatusCode.OK, "text/html"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
            Assert.Contains("Maria &lt;Muster&gt;", html);
            Assert.Contains("mailto:kontakt@example.com", html);
            Assert.DoesNotMatch(@"\{\w+\}", html);
        }
    }

    [Fact]
    public async Task LegalPages_WithoutDetails_AreMissing() =>
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("/impressum", null)).StatusCode);

    [Fact]
    public void Production_WithoutConfiguration_DoesNotStart()
    {
        using var factory = new UiFactory(null, null);

        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    private sealed class UiFactory(string? teamDomain, string? audience) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("CloudflareAccess:TeamDomain", teamDomain);
            builder.UseSetting("CloudflareAccess:Audience", audience);

            // Only the download of Cloudflare's public keys is replaced; validation stays as in production.
            var keys = new OpenIdConnectConfiguration();
            keys.SigningKeys.Add(Key);
            builder.ConfigureServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                o => o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(keys)));
        }
    }
}
