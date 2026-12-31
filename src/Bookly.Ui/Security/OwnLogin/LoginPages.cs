using System.Net;
using System.Security.Claims;
using System.Text;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>What people see before they are signed in. Plain pages, because the rest of the application needs a login.</summary>
internal static class LoginPages
{
    public const string SignInPath = "/anmelden";
    public const string SignOutPath = "/abmelden";
    public const string DemoPath = "/demo";
    public const string ReturnUrl = "zurueck";

    public static void Map(WebApplication app, string googleScheme, string? appleScheme, bool offersDemo)
    {
        var hasLegalPages = app.Services.GetRequiredService<LegalOptions>().IsConfigured;

        app.MapGet(SignInPath, (HttpContext context, string? zurueck, string? fehler) =>
                HasAccount(context.User) && fehler is null
                    ? Results.LocalRedirect(LocalOrHome(zurueck))
                    : Page(SignIn(zurueck, failed: fehler is not null, offersDemo, hasLegalPages, hasApple: appleScheme is not null)))
            .AllowAnonymous();

        foreach (var (path, scheme) in new[] { ("google", googleScheme), ("apple", appleScheme) })
        {
            if (scheme is null)
                continue;
            app.MapGet($"{SignInPath}/{path}", (string? zurueck) =>
                    Results.Challenge(new AuthenticationProperties { RedirectUri = LocalOrHome(zurueck) }, [scheme]))
                .AllowAnonymous()
                .RequireRateLimiting(OwnLogin.LimitPerAddress);
        }

        app.MapGet(SignOutPath, async (HttpContext context) =>
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.LocalRedirect(SignInPath);
            })
            .AllowAnonymous();

        if (!offersDemo)
            return;
        app.MapGet(DemoPath, async (HttpContext context, string? zurueck) =>
            {
                // A link from elsewhere must not sign anybody out of their own library
                if (!HasAccount(context.User))
                    await context.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(OwnLogin.CreateDemoIdentity()));
                return Results.LocalRedirect(LocalOrHome(zurueck));
            })
            .AllowAnonymous()
            .RequireRateLimiting(OwnLogin.LimitPerAddress);
    }

    private static bool HasAccount(ClaimsPrincipal user) => user.HasClaim(c => c.Type == CloudflareAccess.EmailClaim);

    public static IResult Page(string html) => Results.Text(html, "text/html", Encoding.UTF8);

    /// <summary>The few files the login page shows. Everything else stays behind the login.</summary>
    public static void AllowFiles(IEndpointConventionBuilder staticAssets) => staticAssets.Add(endpoint =>
    {
        if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: { } path } && Files.Contains(path.TrimStart('/')))
            endpoint.Metadata.Add(new AllowAnonymousAttribute());
    });

    private static readonly string[] Files = ["favicon.svg", "fonts/inter-latin-wght-normal.woff2", "fonts/manrope-latin-wght-normal.woff2"];

    private static string SignIn(string? returnUrl, bool failed, bool offersDemo, bool hasLegalPages, bool hasApple)
    {
        var back = WebUtility.HtmlEncode(Uri.EscapeDataString(LocalOrHome(returnUrl)));
        return PlainPage.Render("Anmelden", $"""
        <div class="welcome">
            <p class="brand"><img src="/favicon.svg" alt="">Bookly</p>
            <div class="columns">
                <div>
                    <h1>Was steht bei dir im Regal?</h1>
                    <p class="lead">Deine Bibliothek für zu Hause: Bücher mit dem Handy scannen, den Überblick behalten und mit anderen teilen.</p>
                </div>
                <div class="enter">
                    {(failed ? "<p class=\"error\" role=\"alert\">Die Anmeldung hat nicht geklappt. Bitte versuch es noch einmal.</p>" : "")}
                    {(hasApple ? Button("apple", "Mit Apple anmelden", AppleLogo, back) : "")}
                    {Button("google", "Mit Google anmelden", GoogleLogo, back)}
                    <p class="muted">Beim ersten Mal entsteht dein Konto. Bookly erfährt {(hasApple ? "dabei" : "von Google")} nur deine E-Mail-Adresse und zeigt sie niemandem.{(hasLegalPages ? $" Mit der Anmeldung stimmst du den <a href=\"{LegalPages.Terms}\">Nutzungsbedingungen</a> zu." : "")}</p>
                    {(offersDemo ? $"<a class=\"try\" href=\"{DemoPath.TrimStart('/')}?{ReturnUrl}={back}\" rel=\"nofollow\">Ohne Anmeldung ausprobieren</a>" : "")}
                </div>
            </div>
        </div>
        {LoginShelf.Html}
        <div class="foot">{(hasLegalPages ? $"<a href=\"{LegalPages.Privacy}\">Datenschutz</a><a href=\"{LegalPages.Terms}\">Nutzungsbedingungen</a><a href=\"{LegalPages.Support}\">Hilfe und Kontakt</a><a href=\"{LegalPages.Imprint}\">Impressum</a>" : "")}</div>
        """, LoginShelf.Style);
    }

    private static string Button(string path, string text, string logo, string back) =>
        $"<a class=\"provider\" href=\"{SignInPath.TrimStart('/')}/{path}?{ReturnUrl}={back}\">{logo}{text}</a>";

    // Apple and Google ask for their unchanged logos on buttons that lead to them
    private const string AppleLogo = """
        <svg viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M12.152 6.896c-.948 0-2.415-1.078-3.96-1.04-2.04.027-3.91 1.183-4.961 3.014-2.117 3.675-.546 9.103 1.519 12.09 1.013 1.454 2.208 3.09 3.792 3.039 1.52-.065 2.09-.987 3.935-.987 1.831 0 2.35.987 3.96.948 1.637-.026 2.676-1.48 3.676-2.948 1.156-1.688 1.636-3.325 1.662-3.415-.039-.013-3.182-1.221-3.22-4.857-.026-3.04 2.48-4.494 2.597-4.559-1.429-2.09-3.623-2.324-4.39-2.376-2-.156-3.675 1.09-4.61 1.09zM15.53 3.83c.843-1.012 1.4-2.427 1.245-3.83-1.207.052-2.662.805-3.532 1.818-.78.896-1.454 2.338-1.273 3.714 1.338.104 2.715-.688 3.559-1.701"/></svg>
        """;

    private const string GoogleLogo = """
        <svg viewBox="0 0 48 48" aria-hidden="true"><path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"/><path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"/><path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"/><path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"/></svg>
        """;

    /// <summary>A link to the login must not lead to a foreign website afterwards.</summary>
    internal static string LocalOrHome(string? url) =>
        url is ['/', ..] && url is not ['/', '/' or '\\', ..] && !url.Any(char.IsControl) ? url : "/";
}
