using System.Net;
using System.Security.Cryptography;
using Bookly.Ui.Security;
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
        string issuer = Issuer, string audience = Audience, RsaSecurityKey? key = null, int validMinutes = 10) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddHours(-1),
            Expires = DateTime.UtcNow.AddMinutes(validMinutes),
            Claims = new Dictionary<string, object> { ["email"] = "reader@example.com" },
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
