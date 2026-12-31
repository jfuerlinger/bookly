using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bookly.Ui.Services;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>
/// Lets programs act for a person (OAuth 2.1): they register themselves (RFC 7591), send the person to the
/// browser and get tokens with PKCE. Because anybody can register a program under any name, the person is asked
/// every time and sees where the access goes.
/// </summary>
internal static class OAuthServer
{
    public const string ResourceMetadataPath = "/.well-known/oauth-protected-resource";
    private const string AuthorizePath = "/oauth/authorize";
    private const string RegisterPath = "/oauth/register";
    private const string Decision = "entscheidung";
    private const string Allow = "erlauben";

    public static void Add(WebApplicationBuilder builder, OwnLoginOptions options)
    {
        var directory = builder.Configuration["DataProtection:KeyPath"];
        if (string.IsNullOrEmpty(directory))
        {
            if (!builder.Environment.IsDevelopment())
                throw new InvalidOperationException("DataProtection:KeyPath fehlt, dort liegen die Schlüssel der Anmeldung.");
            directory = Directory.CreateTempSubdirectory("bookly-login").FullName;
        }

        builder.Services.AddDbContext<OAuthStore>(store => store
            .UseSqlite($"Data Source={Path.Combine(directory, OAuthStore.FileName)}")
            .UseOpenIddict());
        builder.Services.AddHostedService<OAuthCleanup>();

        builder.Services.AddOpenIddict()
            .AddCore(core => core.UseEntityFrameworkCore().UseDbContext<OAuthStore>())
            .AddServer(server =>
            {
                server.SetIssuer(new Uri(Issuer(options)))
                    .SetAuthorizationEndpointUris(AuthorizePath)
                    .SetTokenEndpointUris("/oauth/token")
                    .SetRevocationEndpointUris("/oauth/revoke");
                server.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange();
                server.Configure(o =>
                {
                    // "plain" protects nothing
                    o.CodeChallengeMethods.Clear();
                    o.CodeChallengeMethods.Add(CodeChallengeMethods.Sha256);
                });
                // There is one resource and one permission: the person's whole library
                server.DisableScopeValidation().DisableResourceValidation();
                server.IgnoreScopePermissions().IgnoreResourcePermissions();

                // Looked up at every call, so that revoking works at once
                server.UseReferenceAccessTokens().UseReferenceRefreshTokens();
                server.SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(2))
                    .SetAccessTokenLifetime(TimeSpan.FromHours(1))
                    .SetRefreshTokenLifetime(TimeSpan.FromDays(90));
                server.AddSigningKey(OAuthKeys.LoadOrCreate(directory, "oauth-signing"))
                    .AddEncryptionKey(OAuthKeys.LoadOrCreate(directory, "oauth-encryption"));

                server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler => handler
                    .UseInlineHandler(context =>
                    {
                        context.Metadata["registration_endpoint"] = options.Origin + RegisterPath;
                        context.TokenEndpointAuthenticationMethods.Clear();
                        context.TokenEndpointAuthenticationMethods.Add("none");
                        context.RevocationEndpointAuthenticationMethods.Clear();
                        context.RevocationEndpointAuthenticationMethods.Add("none");
                        return default;
                    })
                    .SetOrder(int.MaxValue - 1000));

                var http = server.UseAspNetCore().EnableAuthorizationEndpointPassthrough();
                if (options.PublicUrl!.Scheme != Uri.UriSchemeHttps)
                    http.DisableTransportSecurityRequirement();
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.EnableTokenEntryValidation();
                validation.UseAspNetCore();
            });
    }

    public static void Map(WebApplication app, OwnLoginOptions options)
    {
        using (var scope = app.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<OAuthStore>().Database.EnsureCreated();

        foreach (var resource in new[] { "", "/mcp" })
        {
            app.MapGet(ResourceMetadataPath + resource, () => new Dictionary<string, object>
            {
                ["resource"] = options.Origin + resource,
                ["authorization_servers"] = new[] { Issuer(options) },
                ["bearer_methods_supported"] = new[] { "header" },
            }).AllowAnonymous();
        }

        app.MapPost(RegisterPath, RegisterAsync)
            .AllowAnonymous()
            .RequireRateLimiting(OwnLogin.LimitPerAddress);
        app.MapMethods(AuthorizePath, [HttpMethods.Get, HttpMethods.Post], AuthorizeAsync)
            .AllowAnonymous()
            .RequireRateLimiting(OwnLogin.LimitPerAddress)
            .DisableAntiforgery();
    }

    private static async Task<IResult> RegisterAsync(
        RegistrationRequest request, HttpContext context, IOpenIddictApplicationManager applications, TimeProvider time, CancellationToken ct)
    {
        var addresses = (request.RedirectUris ?? [])
            .Select(text => Uri.TryCreate(text, UriKind.Absolute, out var uri) && IsAllowedRedirect(uri) ? uri : null)
            .ToList();
        if (addresses.Count is 0 or > 10 || addresses.Contains(null))
        {
            return Results.Json(
                new { error = "invalid_redirect_uri", error_description = "https, loopback http or a private scheme is required." },
                statusCode: StatusCodes.Status400BadRequest);
        }

        var name = new string([.. (request.ClientName ?? "").Where(c => !char.IsControl(c)).Take(60)]).Trim();
        var now = time.GetUtcNow();
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = Guid.NewGuid().ToString("N"),
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Explicit,
            DisplayName = name.Length == 0 ? null : name,
            Permissions =
            {
                Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode, Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
            },
            Properties = { [OAuthCleanup.LastUsed] = JsonSerializer.SerializeToElement(now) },
        };
        descriptor.RedirectUris.UnionWith(addresses!);
        await applications.CreateAsync(descriptor, ct);

        return Results.Json(
            new Dictionary<string, object>
            {
                ["client_id"] = descriptor.ClientId,
                ["client_id_issued_at"] = now.ToUnixTimeSeconds(),
                ["client_name"] = name,
                ["redirect_uris"] = request.RedirectUris!,
                ["grant_types"] = new[] { GrantTypes.AuthorizationCode, GrantTypes.RefreshToken },
                ["response_types"] = new[] { ResponseTypes.Code },
                ["token_endpoint_auth_method"] = "none",
            },
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> AuthorizeAsync(
        HttpContext context, IOpenIddictApplicationManager applications, IAntiforgery antiforgery, TimeProvider time, CancellationToken ct)
    {
        // Validated by OpenIddict already: known program, registered address, PKCE
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("No OAuth request.");
        var login = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var email = login.Principal?.FindFirstValue(CloudflareAccess.EmailClaim);
        // In the demo programs work with the samples of the visitor, never with somebody's library
        var demo = email is null ? login.Principal?.FindFirstValue(OwnLogin.DemoClaim) : null;
        var isSignedIn = email is not null || demo is not null;

        if (request.HasPromptValue(PromptValues.None))
            return Refuse(!isSignedIn ? Errors.LoginRequired : Errors.ConsentRequired);

        var application = await applications.FindByClientIdAsync(request.ClientId!, ct)
            ?? throw new InvalidOperationException("The program is gone.");

        if (HttpMethods.IsGet(context.Request.Method))
        {
            var signIn = $"{LoginPages.SignInPath}?{LoginPages.ReturnUrl}={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}";
            if (!isSignedIn)
                return Results.LocalRedirect(signIn);

            var target = new Uri(request.RedirectUri!);
            // Browsers apply "form-action" also to the redirect that follows the form
            context.Response.Headers.ContentSecurityPolicy =
                "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'self' "
                + (IsWeb(target) ? target.GetLeftPart(UriPartial.Authority) : $"{target.Scheme}:");
            context.Response.Headers.CacheControl = "no-store";
            var name = await applications.GetDisplayNameAsync(application, ct);
            return LoginPages.Page(ConsentPage(name, target, email, signIn, request, antiforgery.GetAndStoreTokens(context)));
        }

        if (!isSignedIn || !await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest("Die Anmeldung ist abgelaufen. Bitte beginn im Programm noch einmal.");
        if ((string?)request[Decision] != Allow)
            return Refuse(Errors.AccessDenied);

        var descriptor = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(descriptor, application, ct);
        descriptor.Properties[OAuthCleanup.LastUsed] = JsonSerializer.SerializeToElement(time.GetUtcNow());
        await applications.UpdateAsync(application, descriptor, ct);

        var identity = demo is not null
            ? OwnLogin.CreateDemoIdentity("OAuth", demo)
            : OwnLogin.CreateIdentity(
                "OAuth", email!, login.Principal!.FindFirstValue(OwnLogin.SignedInAtClaim)
                    ?? throw new InvalidOperationException("The login has no time."));
        identity.AddClaim(new Claim(Claims.Subject, email ?? $"demo:{demo}"));
        identity.SetDestinations(_ => [Destinations.AccessToken]);
        var principal = new ClaimsPrincipal(identity);
        // Programs stay signed in, whether they asked for it or not
        principal.SetScopes(Scopes.OfflineAccess);
        principal.SetResources(request.GetResources());
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static IResult Refuse(string error) => Results.Forbid(
        new AuthenticationProperties(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
        }),
        [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);

    private static string ConsentPage(
        string? name, Uri target, string? email, string signIn, OpenIddictRequest request, AntiforgeryTokenSet antiforgery)
    {
        var where = target.IsLoopback
            ? "Das Programm läuft auf diesem Gerät."
            : IsWeb(target)
                ? $"Der Zugriff geht an <strong>{Encode(target.IdnHost)}</strong>."
                : $"Der Zugriff geht an die App <strong>{Encode(target.Scheme)}</strong> auf diesem Gerät.";
        var fields = request.GetParameters()
            .SelectMany(p => ((ImmutableArray<string?>?)p.Value ?? []).Select(value => (p.Key, Value: value)))
            .Where(p => p.Key != Decision)
            .Append((antiforgery.FormFieldName, antiforgery.RequestToken))
            .Select(p => $"<input type=\"hidden\" name=\"{Encode(p.Item1)}\" value=\"{Encode(p.Item2)}\">");

        var (access, account) = email is null
            ? ("auf deine Demo zugreifen. Es sieht nur die Beispieldaten und was du dort geändert hast.",
                $"Du bist in der Demo. <a href=\"{Encode(signIn)}\">Mit deinem Konto anmelden</a>")
            : ("auf deine Bibliothek, deine Freunde und deine Nachrichten zugreifen. Es kann alles, was du in Bookly kannst.",
                $"Angemeldet als {Encode(email)}");

        return PlainPage.Render("Zugriff erlauben", $"""
            <h1>Zugriff erlauben?</h1>
            <p><strong>{Encode(name ?? "Ein Programm ohne Namen")}</strong> möchte {access}</p>
            <p>{where}</p>
            <p>Den Namen hat das Programm selbst gewählt. Erlaube den Zugriff nur, wenn du die Anmeldung gerade selbst gestartet hast.</p>
            <form method="post" action="{AuthorizePath}">
            {string.Concat(fields)}
            <button class="button" name="{Decision}" value="{Allow}">Erlauben</button>
            <button class="button secondary" name="{Decision}" value="ablehnen">Ablehnen</button>
            </form>
            <p class="muted">{account}</p>
            """);
    }

    /// <summary>With the slash everywhere, because strict clients compare it letter by letter (RFC 8414).</summary>
    private static string Issuer(OwnLoginOptions options) => options.Origin + "/";

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static bool IsWeb(Uri uri) => uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;

    /// <summary>Private schemes are reversed domain names (RFC 8252), which rules out "javascript:" and the like.</summary>
    internal static bool IsAllowedRedirect(Uri uri) =>
        uri.Fragment.Length == 0 && uri.UserInfo.Length == 0
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback) || uri.Scheme.Contains('.'));

    private sealed record RegistrationRequest(
        [property: JsonPropertyName("redirect_uris")] string[]? RedirectUris,
        [property: JsonPropertyName("client_name")] string? ClientName);
}
