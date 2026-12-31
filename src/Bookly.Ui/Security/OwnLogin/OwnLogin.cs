using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using OpenIddict.Validation.AspNetCore;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>
/// Login with a Google or Apple account, without anything in front of Bookly. Browsers get a cookie. Programs (iOS app,
/// CLI, assistants) get tokens from <see cref="OAuthServer"/>, after the person agreed in the browser.
/// </summary>
internal static class OwnLogin
{
    /// <summary>When the person proved who they are, in seconds since 1970.</summary>
    public const string SignedInAtClaim = "signed_in_at";
    /// <summary>
    /// Marks a visitor of the demo, also in the tokens of programs they let in. They have no e-mail claim
    /// on purpose, so nothing can mistake them for somebody with an account.
    /// </summary>
    public const string DemoClaim = "demo";
    public const string LimitPerAddress = "address";

    private const string Scheme = "Bookly";
    private const string Google = OpenIdConnectDefaults.AuthenticationScheme;

    public static void Add(WebApplicationBuilder builder, OwnLoginOptions options)
    {
        var secure = options.PublicUrl!.Scheme == Uri.UriSchemeHttps;
        if (!secure && !options.PublicUrl.IsLoopback)
            throw new InvalidOperationException($"{OwnLoginOptions.SectionName}:PublicUrl braucht https.");

        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(TimeProvider.System);
        var directory = KeyDirectory(builder);
        var authentication = builder.Services
            .AddAuthentication(Scheme)
            .AddPolicyScheme(Scheme, null, policy => policy.ForwardDefaultSelector = context =>
                // Assistants never come with a browser's cookie, so accepting one would only help an attacker
                context.Request.Path.StartsWithSegments("/mcp")
                || (IsForPrograms(context) && context.Request.Headers.Authorization.Count > 0)
                    ? OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
                    : CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(cookie =>
            {
                // "__Host-" makes browsers refuse cookies that another subdomain has set
                cookie.Cookie.Name = secure ? "__Host-bookly" : "bookly";
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.Cookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
                cookie.ExpireTimeSpan = TimeSpan.FromDays(30);
                cookie.SlidingExpiration = true;
                cookie.LoginPath = LoginPages.SignInPath;
                cookie.ReturnUrlParameter = LoginPages.ReturnUrl;
                cookie.Events.OnRedirectToLogin = context =>
                {
                    if (IsForPrograms(context.HttpContext) || !HttpMethods.IsGet(context.Request.Method))
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    else
                        context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(Google, google =>
            {
                google.Authority = options.GoogleAuthority;
                google.RequireHttpsMetadata = !new Uri(options.GoogleAuthority).IsLoopback;
                google.ClientId = options.GoogleClientId;
                google.ClientSecret = options.GoogleClientSecret;
                google.CallbackPath = "/signin-google";
                google.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                google.ResponseType = OpenIdConnectResponseType.Code;
                google.ResponseMode = OpenIdConnectResponseMode.Query;
                google.UsePkce = true;
                google.MapInboundClaims = false;
                google.Scope.Clear();
                google.Scope.Add("openid");
                google.Scope.Add("email");
                google.Prompt = "select_account";
                foreach (var cookie in new[] { google.CorrelationCookie, google.NonceCookie })
                {
                    cookie.SameSite = SameSiteMode.Lax;
                    cookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
                }
                google.Events.OnTokenValidated = OnConfirmed;
                google.Events.OnRemoteFailure = OnFailed;
            });
        if (options.HasApple)
            AppleLogin.Add(builder, authentication, options, directory);

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasClaim(
                    c => c.Type == CloudflareAccess.EmailClaim || c.Type == DemoClaim))
                .Build());

        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LimitPerAddress, context => RateLimitPartition.GetFixedWindowLimiter(
                // Set by the Cloudflare tunnel, which is the only way in from the internet
                context.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? context.Connection.RemoteIpAddress?.ToString() ?? "",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });

        OAuthServer.Add(builder, options, directory);
    }

    /// <summary>Next to the keys of the sessions, which have to survive an update as well.</summary>
    private static string KeyDirectory(WebApplicationBuilder builder)
    {
        var directory = builder.Configuration["DataProtection:KeyPath"];
        if (!string.IsNullOrEmpty(directory))
            return directory;
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("DataProtection:KeyPath fehlt, dort liegen die Schlüssel der Anmeldung.");
        return Directory.CreateTempSubdirectory("bookly-login").FullName;
    }

    /// <summary>Has to run before anything that builds addresses or checks the login.</summary>
    public static void Use(WebApplication app)
    {
        if (app.Services.GetService<OwnLoginOptions>() is not { } options)
            return;

        var publicUrl = options.PublicUrl!;
        app.Use(async (context, next) =>
        {
            // The tunnel ends TLS, so the request itself does not know its address
            context.Request.Scheme = publicUrl.Scheme;
            context.Request.Host = new HostString(publicUrl.Authority);

            if (IsForPrograms(context))
            {
                // Its page needs a login, so programs would be sent there instead of getting their answer
                context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
                context.Response.OnStarting(() =>
                {
                    // Tells programs where to sign in (RFC 9728)
                    if (context.Response.StatusCode == StatusCodes.Status401Unauthorized
                        && !context.Request.Path.StartsWithSegments("/oauth"))
                    {
                        var resource = context.Request.Path.StartsWithSegments("/mcp") ? "/mcp" : "";
                        context.Response.Headers.WWWAuthenticate =
                            $"Bearer resource_metadata=\"{options.Origin}{OAuthServer.ResourceMetadataPath}{resource}\"";
                    }
                    return Task.CompletedTask;
                });
            }
            await next(context);
        });
    }

    public static void UseLimits(WebApplication app)
    {
        if (app.Services.GetService<OwnLoginOptions>() is not null)
            app.UseRateLimiter();
    }

    public static void Map(WebApplication app)
    {
        if (app.Services.GetService<OwnLoginOptions>() is not { } options)
            return;

        if (options.HasApple)
        {
            using var store = app.Services.GetRequiredService<IDbContextFactory<AppleStore>>().CreateDbContext();
            store.Database.EnsureCreated();
        }
        LoginPages.Map(app, Google, options.HasApple ? AppleLogin.Scheme : null, options.Demo);
        OAuthServer.Map(app, options);
    }

    public static ClaimsIdentity CreateIdentity(string authenticationType, string email, string signedInAt) =>
        new([new(CloudflareAccess.EmailClaim, email), new(SignedInAtClaim, signedInAt)],
            authenticationType, CloudflareAccess.EmailClaim, roleType: null);

    /// <summary>Every demo gets a new number and with it a sample library nobody else sees.</summary>
    public static ClaimsIdentity CreateDemoIdentity() =>
        CreateDemoIdentity(CookieAuthenticationDefaults.AuthenticationScheme, Guid.NewGuid().ToString("N"));

    public static ClaimsIdentity CreateDemoIdentity(string authenticationType, string visitor) =>
        new([new(DemoClaim, visitor)], authenticationType, DemoClaim, roleType: null);

    private static bool IsForPrograms(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/mcp") || context.Request.Path.StartsWithSegments("/api")
        || context.Request.Path.StartsWithSegments("/oauth")
        // The iOS app loads covers from the address the pages use, but with its token
        || (context.Request.Path.StartsWithSegments("/covers") && context.Request.Headers.Authorization.Count > 0);

    internal static Task OnFailed(RemoteFailureContext context)
    {
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OwnLogin))
            .LogWarning(context.Failure, "Login with {Provider} failed", context.Scheme.Name);
        context.Response.Redirect($"{LoginPages.SignInPath}?fehler=1");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    internal static Task OnConfirmed(TokenValidatedContext context)
    {
        // Anybody can enter a foreign address there; only a confirmed one says who somebody is
        if (context.Principal?.FindFirstValue("email") is not { Length: > 0 } email
            || !string.Equals(context.Principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase))
        {
            context.Fail("The provider has not confirmed the e-mail address.");
            return Task.CompletedTask;
        }

        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        context.Principal = new ClaimsPrincipal(CreateIdentity(
            CookieAuthenticationDefaults.AuthenticationScheme, email.ToLowerInvariant(),
            now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        context.Properties!.IsPersistent = true;
        return Task.CompletedTask;
    }
}
