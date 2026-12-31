using System.Security.Claims;
using System.Security.Cryptography;
using Bookly.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>
/// Login with an Apple account next to Google. The App Store demands a second way that can hide the e-mail
/// address, and that Apple's permission ends together with the account.
/// </summary>
internal static class AppleLogin
{
    public const string Scheme = "Apple";
    public const string Authority = "https://appleid.apple.com";

    public static void Add(WebApplicationBuilder builder, AuthenticationBuilder authentication, OwnLoginOptions options, string directory)
    {
        var secret = new AppleClientSecret(options, TimeProvider.System);
        // Fails at the start instead of at the first login
        secret.Create();
        builder.Services.AddSingleton(secret);
        builder.Services.AddSingleton<ApplePermissions>();
        builder.Services.AddHttpClient(nameof(ApplePermissions));
        builder.Services.AddDbContextFactory<AppleStore>(store =>
            store.UseSqlite($"Data Source={Path.Combine(directory, AppleStore.FileName)}"));

        authentication.AddOpenIdConnect(Scheme, apple =>
        {
            apple.Authority = Authority;
            apple.ClientId = options.AppleClientId;
            apple.CallbackPath = "/signin-apple";
            apple.SignInScheme = Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme;
            apple.ResponseType = OpenIdConnectResponseType.Code;
            // Apple insists on it as soon as the address is asked for
            apple.ResponseMode = OpenIdConnectResponseMode.FormPost;
            // Not offered by Apple; the client secret and the nonce protect the code
            apple.UsePkce = false;
            apple.MapInboundClaims = false;
            apple.Scope.Clear();
            apple.Scope.Add("openid");
            apple.Scope.Add("email");
            foreach (var cookie in new[] { apple.CorrelationCookie, apple.NonceCookie })
            {
                // The answer is a form that comes from Apple's website
                cookie.SameSite = SameSiteMode.None;
                cookie.SecurePolicy = CookieSecurePolicy.Always;
            }
            apple.Events.OnAuthorizationCodeReceived = context =>
            {
                context.TokenEndpointRequest!.ClientSecret = secret.Create();
                return Task.CompletedTask;
            };
            apple.Events.OnTokenValidated = async context =>
            {
                await OwnLogin.OnConfirmed(context);
                if (context.Result is null && context.TokenEndpointResponse?.RefreshToken is { Length: > 0 } token)
                {
                    await context.HttpContext.RequestServices.GetRequiredService<ApplePermissions>()
                        .KeepAsync(context.Principal!.FindFirstValue(CloudflareAccess.EmailClaim)!, token, context.HttpContext.RequestAborted);
                }
            };
            apple.Events.OnRemoteFailure = OwnLogin.OnFailed;
        });
    }
}

/// <summary>Apple takes a signed token instead of a fixed password.</summary>
internal sealed class AppleClientSecret(OwnLoginOptions options, TimeProvider time)
{
    private readonly ECDsaSecurityKey _key = new(ReadKey(options.ApplePrivateKey!)) { KeyId = options.AppleKeyId };

    public string ClientId => options.AppleClientId!;

    public string Create()
    {
        var now = time.GetUtcNow().UtcDateTime;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.AppleTeamId,
            Audience = AppleLogin.Authority,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = ClientId },
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.EcdsaSha256),
        });
    }

    /// <summary>Accepts the file from Apple as it is, or in one line as environment files need it.</summary>
    private static ECDsa ReadKey(string text)
    {
        try
        {
            var base64 = string.Concat(text.Replace("\\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => line.Trim())
                .Where(line => !line.StartsWith("-----", StringComparison.Ordinal)));
            var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(Convert.FromBase64String(base64), out _);
            return key;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new InvalidOperationException($"{OwnLoginOptions.SectionName}:ApplePrivateKey ist kein Schlüssel von Apple (Datei .p8).", ex);
        }
    }
}

/// <summary>Remembers what Apple needs to end its permission when somebody deletes the account.</summary>
internal sealed class ApplePermissions(
    IDbContextFactory<AppleStore> stores, IDataProtectionProvider protection, IHttpClientFactory clients,
    AppleClientSecret secret, ILogger<ApplePermissions> logger)
{
    private readonly IDataProtector _protector = protection.CreateProtector(nameof(ApplePermissions));

    public async Task KeepAsync(string email, string refreshToken, CancellationToken ct)
    {
        await using var store = await stores.CreateDbContextAsync(ct);
        await store.Permissions.Where(p => p.Email == email).ExecuteDeleteAsync(ct);
        store.Permissions.Add(new ApplePermission { Email = email, Token = _protector.Protect(refreshToken) });
        await store.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(string email, CancellationToken ct)
    {
        await using var store = await stores.CreateDbContextAsync(ct);
        if (await store.Permissions.AsNoTracking().FirstOrDefaultAsync(p => p.Email == email, ct) is not { } permission)
            return;

        // Goes in any case: nothing may remain of a deleted account
        await store.Permissions.Where(p => p.Email == email).ExecuteDeleteAsync(ct);
        try
        {
            using var answer = await clients.CreateClient(nameof(ApplePermissions)).PostAsync(
                $"{AppleLogin.Authority}/auth/revoke",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = secret.ClientId,
                    ["client_secret"] = secret.Create(),
                    ["token"] = _protector.Unprotect(permission.Token),
                    ["token_type_hint"] = "refresh_token",
                }), ct);
            answer.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            // The account is gone already; the person can still remove Bookly in the settings of the Apple account
            logger.LogError(ex, "Apple did not end the permission of a deleted account");
        }
    }
}

/// <summary>Every way to delete an account ends in the same call of the API, whether from a page, the app or a program.</summary>
internal sealed class AccountDeletionHandler(IServiceProvider services) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (request.Method == HttpMethod.Delete && response.IsSuccessStatusCode
            && request.RequestUri?.AbsolutePath.TrimEnd('/') == "/api/library/account"
            && request.Headers.TryGetValues(UserHeader.Name, out var user)
            && services.GetService<ApplePermissions>() is { } permissions)
        {
            // Not the token of the call: closing the page must not stop it
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await permissions.RevokeAsync(UserHeader.Decode(user.First()), timeout.Token);
        }
        return response;
    }
}

/// <summary>Has a file of its own, so that it can change without signing out any program.</summary>
internal sealed class AppleStore(DbContextOptions<AppleStore> options) : DbContext(options)
{
    public const string FileName = "apple-1.db";

    public DbSet<ApplePermission> Permissions => Set<ApplePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ApplePermission>().HasKey(p => p.Email);
}

internal sealed class ApplePermission
{
    public required string Email { get; init; }
    public required string Token { get; init; }
}
