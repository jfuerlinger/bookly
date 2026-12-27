using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Bookly.Ui.Security;

public sealed class CloudflareAccessOptions
{
    public const string SectionName = "CloudflareAccess";

    /// <summary>z. B. https://example.cloudflareaccess.com</summary>
    public string? TeamDomain { get; set; }

    /// <summary>AUD-Tag der Access-Anwendung.</summary>
    public string? Audience { get; set; }

    [MemberNotNullWhen(true, nameof(TeamDomain), nameof(Audience))]
    public bool IsConfigured => !string.IsNullOrWhiteSpace(TeamDomain) && !string.IsNullOrWhiteSpace(Audience);
}

/// <summary>
/// Cloudflare Access handles the login. The app verifies the signed token itself, so that
/// requests reaching the container without passing Cloudflare (e.g. from the LAN) are rejected.
/// </summary>
internal static class CloudflareAccess
{
    public const string TokenHeader = "Cf-Access-Jwt-Assertion";
    public const string EmailClaim = "email";

    public static void AddCloudflareAccess(this WebApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(CloudflareAccessOptions.SectionName).Get<CloudflareAccessOptions>()
            ?? new CloudflareAccessOptions();

        if (!options.IsConfigured)
        {
            if (!builder.Environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    $"{CloudflareAccessOptions.SectionName}:TeamDomain und :Audience müssen gesetzt sein. "
                    + "Ohne sie wäre die Bibliothek für jeden offen.");
            }

            // Local development without a login
            builder.Services.AddAuthentication();
            builder.Services.AddAuthorization();
            return;
        }

        var issuer = options.TeamDomain.TrimEnd('/');

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.MapInboundClaims = false;
                jwt.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    $"{issuer}/cdn-cgi/access/certs", new SigningKeyRetriever(), new HttpDocumentRetriever());
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = issuer,
                    ValidAudience = options.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = EmailClaim,
                };
                jwt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        // Only the header set by Cloudflare counts, not "Authorization"
                        context.Token = context.Request.Headers[TokenHeader];
                        if (string.IsNullOrEmpty(context.Token))
                            context.NoResult();
                        return Task.CompletedTask;
                    },
                };
            });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                // Service tokens have no address and therefore no library
                .RequireClaim(EmailClaim)
                .Build());
    }

    /// <summary>Cloudflare publishes only a key set, not a full OpenID discovery document.</summary>
    private sealed class SigningKeyRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address, IDocumentRetriever retriever, CancellationToken cancel)
        {
            var keySet = new JsonWebKeySet(await retriever.GetDocumentAsync(address, cancel));
            var configuration = new OpenIdConnectConfiguration();
            foreach (var key in keySet.GetSigningKeys())
                configuration.SigningKeys.Add(key);
            return configuration;
        }
    }
}
