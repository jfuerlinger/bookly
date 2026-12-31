using System.Collections.Immutable;
using System.Net;
using Bookly.Ui.Services;
using Microsoft.AspNetCore.Antiforgery;
using OpenIddict.Abstractions;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>Asks the person whether a program may act for them. Looks like the login page, with the program as a new book for the shelf.</summary>
internal static class ConsentPage
{
    /// <param name="email">Null for visitors of the demo.</param>
    /// <param name="signIn">Address of the login page that leads back to this question.</param>
    public static string Render(
        string? name, Uri target, string? email, string signIn, OpenIddictRequest request, AntiforgeryTokenSet antiforgery)
    {
        var where = target.IsLoopback
            ? "Das Programm läuft auf diesem Gerät."
            : OAuthServer.IsWeb(target)
                ? $"Der Zugriff geht an <strong>{Encode(target.IdnHost)}</strong>."
                : $"Der Zugriff geht an die App <strong>{Encode(target.Scheme)}</strong> auf diesem Gerät.";
        var fields = request.GetParameters()
            .SelectMany(p => ((ImmutableArray<string?>?)p.Value ?? []).Select(value => (p.Key, Value: value)))
            .Where(p => p.Key != OAuthServer.Decision)
            .Append((antiforgery.FormFieldName, antiforgery.RequestToken))
            .Select(p => $"<input type=\"hidden\" name=\"{Encode(p.Item1)}\" value=\"{Encode(p.Item2)}\">");

        var (access, account) = email is null
            ? ("auf deine Demo zugreifen. Es sieht nur die Beispieldaten und was du dort geändert hast.",
                $"Du bist in der Demo. <a href=\"{Encode(signIn)}\">Mit deinem Konto anmelden</a>")
            : ("auf deine Bibliothek, deine Freunde und deine Nachrichten zugreifen. Es kann alles, was du in Bookly kannst.",
                $"Angemeldet als {Encode(email)}");

        return PlainPage.Render("Zugriff erlauben", $"""
            <div class="welcome">
                <p class="brand"><img src="/favicon.svg" alt="">Bookly</p>
                <div class="columns">
                    <div>
                        <h1>Zugriff auf dein Regal erlauben?</h1>
                        <p class="lead"><strong>{Encode(name ?? "Ein Programm ohne Namen")}</strong> möchte {access}</p>
                        <p class="lead where">{where}</p>
                    </div>
                    <div class="enter">
                        <p class="check">Den Namen hat das Programm selbst gewählt. Erlaube den Zugriff nur, wenn du die Anmeldung gerade selbst gestartet hast.</p>
                        <form method="post" action="{OAuthServer.AuthorizePath}">
                        {string.Concat(fields)}
                        <button class="allow" name="{OAuthServer.Decision}" value="{OAuthServer.Allow}">Erlauben</button>
                        <button class="deny" name="{OAuthServer.Decision}" value="ablehnen">Ablehnen</button>
                        </form>
                        <p class="muted">{account}</p>
                    </div>
                </div>
            </div>
            {LoginShelf.Render(guest: name ?? "Ohne Namen")}
            <div class="foot"></div>
            """, LoginShelf.Style + Style);
    }

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? "");

    private const string Style = """

                body { --s: clamp(12rem, 34vh, 26rem); }
                h1 { font-size: clamp(2.25rem, 5.4vw, 4.25rem); }
                .where { margin-top: .75rem; }
                .check { padding-left: 1rem; border-left: 4px solid #b4543c; font-size: .9375rem; line-height: 1.5; }
                form { display: grid; gap: .75rem; }
                form button { min-height: 3.5rem; padding: .75rem 1rem; border: 2px solid transparent; border-radius: 2rem; font: inherit; font-weight: 600; cursor: pointer; transition: transform .2s; }
                form button:hover { transform: translateY(-2px); }
                .allow { color: light-dark(#e3e3e3, #1f1f1f); background: light-dark(#131314, #fff); }
                .deny { color: inherit; background: none; border-color: light-dark(#7b8491, #7d8894); }
                /* Room above the books, where the new one waits */
                .shelf { height: calc(var(--s) * 1.12); }
                .guest { z-index: 1; margin: 0 calc(var(--s) * .03); translate: 0 calc(var(--s) * -.3); border-radius: 3px; box-shadow: 0 1.25rem 1.5rem -.75rem rgb(0 0 0 / .45);
                         animation: arrive .9s 1.3s cubic-bezier(.2, .8, .3, 1) backwards; }
                .guest b { max-height: 86%; overflow: hidden; text-overflow: ellipsis; font-size: calc(var(--s) * .06); line-height: 1.3; }
                .guest::after { content: ""; top: calc(100% + var(--s) * .3 - 3px); height: 3px; background: #b4543c; opacity: 1; }
                @keyframes arrive { from { opacity: 0; transform: translateY(-4rem); } }
                @media (max-width: 59.99rem) {
                    body { --s: clamp(9rem, 27vh, 16rem); }
                    .welcome { padding-top: 1.25rem; padding-bottom: 1rem; }
                    .columns { padding-top: 1.25rem; gap: 1.25rem; }
                    .lead { font-size: 1rem; }
                    form { grid-template-columns: 1fr 1fr; }
                }
                @media (prefers-reduced-motion: reduce) { .guest { animation: none; } form button { transition: none; } }
        """;
}
