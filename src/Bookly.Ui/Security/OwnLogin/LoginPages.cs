using System.Net;
using System.Text;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>What people see before they are signed in. Plain pages, because the rest of the application needs a login.</summary>
internal static class LoginPages
{
    public const string SignInPath = "/anmelden";
    public const string SignOutPath = "/abmelden";
    public const string ReturnUrl = "zurueck";

    public static void Map(WebApplication app, string googleScheme)
    {
        var hasLegalPages = app.Services.GetRequiredService<LegalOptions>().IsConfigured;

        app.MapGet(SignInPath, (HttpContext context, string? zurueck, string? fehler) =>
                context.User.Identity?.IsAuthenticated == true && fehler is null
                    ? Results.LocalRedirect(LocalOrHome(zurueck))
                    : Page(SignIn(zurueck, failed: fehler is not null, hasLegalPages)))
            .AllowAnonymous();

        app.MapGet($"{SignInPath}/google", (string? zurueck) =>
                Results.Challenge(new AuthenticationProperties { RedirectUri = LocalOrHome(zurueck) }, [googleScheme]))
            .AllowAnonymous()
            .RequireRateLimiting(OwnLogin.LimitPerAddress);

        app.MapGet(SignOutPath, async (HttpContext context) =>
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.LocalRedirect(SignInPath);
            })
            .AllowAnonymous();
    }

    public static IResult Page(string html) => Results.Text(html, "text/html", Encoding.UTF8);

    private static string SignIn(string? returnUrl, bool failed, bool hasLegalPages) => PlainPage.Render("Anmelden", $"""
        <h1>Bookly</h1>
        <p>Deine Bibliothek für zu Hause: Bücher mit dem Handy scannen, den Überblick behalten und mit anderen teilen.</p>
        {(failed ? "<p class=\"error\" role=\"alert\">Die Anmeldung hat nicht geklappt. Bitte versuch es noch einmal.</p>" : "")}
        <p><a class="button" href="{SignInPath.TrimStart('/')}/google?{ReturnUrl}={WebUtility.HtmlEncode(Uri.EscapeDataString(LocalOrHome(returnUrl)))}">Mit Google anmelden</a></p>
        <p class="muted">Beim ersten Mal entsteht dein Konto. Bookly erfährt von Google nur deine E-Mail-Adresse und zeigt sie niemandem.</p>
        {(hasLegalPages ? $"<p><a href=\"{LegalPages.Privacy}\">Datenschutz</a> · <a href=\"{LegalPages.Imprint}\">Impressum</a></p>" : "")}
        """);

    /// <summary>A link to the login must not lead to a foreign website afterwards.</summary>
    internal static string LocalOrHome(string? url) =>
        url is ['/', ..] && url is not ['/', '/' or '\\', ..] && !url.Any(char.IsControl) ? url : "/";
}
