using System.Globalization;
using System.Net;
using System.Text;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>The bookshelf of the login page. Its middle repeats the logo: upright books and one that leans against them.</summary>
internal static class LoginShelf
{
    /// <summary>Enough books on each side for the widest screens; narrow ones cut them off at both ends.</summary>
    private const int BooksPerSide = 23;

    private sealed record Spine(string Title, string Color, double Height, double Width, string Band = "");

    // Invented spines of books in the public domain. Height and width are parts of the height of the shelf.
    private static readonly Spine[] Spines =
    [
        new("Der Prozess", "#2f3a4c", .84, .125, "lines"),
        new("", "#cdbfa5", .70, .075, "block"),
        new("Effi Briest", "#7a3f43", .76, .135, "frame"),
        new("Bergkristall", "#8497ad", .66, .105),
        new("", "#46587a", .80, .06, "lines"),
        new("Radetzkymarsch", "#a8803f", .88, .15, "frame"),
        new("Bartleby", "#d9cfbc", .62, .09, "lines"),
        new("", "#3d5548", .73, .10, "block"),
        new("Schachnovelle", "#262b33", .79, .115, "block"),
        new("Alice im Wunderland", "#54706a", .90, .14, "lines"),
        new("", "#9a5b45", .67, .07),
        new("Der Schimmelreiter", "#3b4f66", .86, .13, "frame"),
        new("", "#b9ab90", .77, .055, "lines"),
        new("Die Verwandlung", "#8c4a3c", .81, .12, "lines"),
        new("Krambambuli", "#c9b27c", .69, .11, "block"),
        new("", "#5a4a5e", .85, .085, "frame"),
        new("Traumnovelle", "#4d4260", .74, .11, "lines"),
        new("Rezepte von Oma", "#c7b9a6", .78, .16, "frame"),
        new("", "#2f3a4c", .64, .065),
        new("Die Welt von Gestern", "#6b5a45", .91, .155, "lines"),
        new("Moby Dick", "#33475c", .82, .145, "block"),
        new("Emma", "#b98d86", .65, .085, "lines"),
        new("", "#3a3f4a", .76, .06),
        new("Die Schatzinsel", "#56684a", .83, .12, "frame"),
        new("Dracula", "#6d2f35", .74, .105, "block"),
        new("", "#cfc3ad", .87, .08, "lines"),
        new("Nathan der Weise", "#8b7a5c", .80, .115),
        new("Jane Eyre", "#5f7488", .71, .10, "frame"),
        new("", "#a4683f", .66, .07, "lines"),
        new("Faust", "#2b2f36", .89, .15, "frame"),
        new("Peter Pan", "#6f8a78", .68, .095, "lines"),
        new("Frankenstein", "#4b4f57", .77, .125, "block"),
        new("", "#7f8d80", .85, .09, "block"),
    ];

    public static string Html { get; } = Render(guest: null);

    /// <param name="guest">Title of a book that waits above a gap next to the logo.</param>
    public static string Render(string? guest)
    {
        var html = new StringBuilder("""<div class="shelf" aria-hidden="true"><div class="books">""");
        for (var i = BooksPerSide; i > 0; i--)
            Append(html, Spines[((Spines.Length * 2) - i) % Spines.Length], distance: i);
        Append(html, new("Bookly", "#4a5d80", .8, .12, "logo"), distance: 0);
        if (guest is not null)
            Append(html, new(guest, "#b4543c", .74, .16, "guest"), distance: 0);
        for (var i = 1; i <= BooksPerSide; i++)
            Append(html, Spines[(i - 1) % Spines.Length], distance: i);
        return html.Append("</div></div>").ToString();
    }

    private static void Append(StringBuilder html, Spine spine, int distance) =>
        html.Append(CultureInfo.InvariantCulture,
            $"""<span class="book {spine.Band}{(IsLight(spine.Color) ? " light" : "")}" style="--c:{spine.Color};--h:{spine.Height};--w:{spine.Width};--i:{distance}"><b>{WebUtility.HtmlEncode(spine.Title)}</b></span>""");

    private static bool IsLight(string color)
    {
        var rgb = Convert.FromHexString(color.AsSpan(1));
        return (0.299 * rgb[0]) + (0.587 * rgb[1]) + (0.114 * rgb[2]) > 140;
    }

    public const string Style = """
                @font-face { font-family: Manrope; font-weight: 200 800; font-display: swap; src: url('/fonts/manrope-latin-wght-normal.woff2') format('woff2'); }
                @font-face { font-family: Inter; font-weight: 100 900; font-display: swap; src: url('/fonts/inter-latin-wght-normal.woff2') format('woff2'); }
                *, *::before, *::after { box-sizing: border-box; }
                body { --s: clamp(12rem, 40vh, 30rem); max-width: none; min-height: 100vh; min-height: 100dvh; padding: 0; display: flex; flex-direction: column;
                       font-family: Inter, system-ui, sans-serif; overflow-x: hidden; }
                main { flex: 1; display: flex; flex-direction: column; }
                p, h1 { margin: 0; }
                :focus-visible { outline: 3px solid light-dark(#46587a, #b0bfd8); outline-offset: 3px; }
                .welcome { flex: 1; width: 100%; max-width: 76rem; margin: 0 auto; padding: clamp(1.25rem, 4vh, 2.5rem) clamp(1.5rem, 5vw, 4rem) clamp(2rem, 5vh, 3.5rem);
                           display: flex; flex-direction: column; }
                .brand { display: flex; align-items: center; gap: .625rem; font: 700 1.25rem/1 Manrope, system-ui, sans-serif; }
                .brand img { width: 2rem; height: 2rem; }
                .columns { margin: auto 0; padding-top: 2rem; display: grid; gap: 1.75rem; }
                h1 { font: 800 clamp(2.5rem, 6.2vw, 5rem)/1.04 Manrope, system-ui, sans-serif; letter-spacing: -.035em; text-wrap: balance; }
                .lead { margin-top: clamp(1rem, 2.5vh, 1.5rem); max-width: 34rem; font-size: 1.0625rem; text-wrap: pretty; }
                .enter { display: grid; gap: 1rem; max-width: 24rem; }
                .provider { display: flex; align-items: center; justify-content: center; gap: .75rem; min-height: 3.5rem; padding: .75rem 1.5rem; border-radius: 2rem;
                          font-weight: 600; text-decoration: none; color: light-dark(#e3e3e3, #1f1f1f); background: light-dark(#131314, #fff); transition: transform .2s; }
                .provider:hover { transform: translateY(-2px); }
                .provider svg { width: 1.25rem; height: 1.25rem; flex: none; }
                .try { display: flex; align-items: center; justify-content: center; min-height: 3rem; padding: .5rem 1.5rem; border-radius: 2rem; font-weight: 600;
                       text-decoration: none; background: light-dark(#e3e8f0, #2a3444); }
                .enter .muted { font-size: .875rem; line-height: 1.5; }
                .enter .error { padding: .75rem 1rem; border-radius: .75rem; background: light-dark(#f7e6e8, #40252a); }
                @media (min-width: 60rem) {
                    .columns { grid-template-columns: 1fr 22rem; align-items: end; gap: 4rem; }
                }

                .shelf { height: var(--s); overflow: hidden; }
                .books { height: 100%; display: flex; align-items: flex-end; justify-content: center; }
                .book { position: relative; flex: none; width: calc(var(--w) * var(--s)); height: calc(var(--h) * var(--s)); margin-right: 1px;
                        display: flex; align-items: center; justify-content: center; border-radius: 3px 3px 0 0; color: #f3efe6; background: var(--c);
                        animation: put .5s calc(var(--i) * 45ms) cubic-bezier(.2, .8, .3, 1) backwards; }
                .book.light { color: #2b3038; }
                .book b { writing-mode: vertical-rl; rotate: 180deg; white-space: nowrap; font: 700 calc(var(--s) * .046)/1 Manrope, system-ui, sans-serif; letter-spacing: .01em; }
                .book::before, .book::after { position: absolute; left: 0; right: 0; opacity: .55; }
                .lines::before, .lines::after { content: ""; height: 5px; border: solid currentColor; border-width: 1px 0; }
                .lines::before { top: 7%; }
                .lines::after { bottom: 7%; }
                .block::after { content: ""; bottom: 9%; height: 9%; background: currentColor; opacity: .3; }
                .frame::before { content: ""; inset: 5% 14%; border: 1px solid currentColor; border-radius: 2px; }
                /* sin 13° = 0.225: the upper corner just touches the neighbour */
                .logo { margin-left: calc(var(--h) * var(--s) * .225); margin-right: calc(var(--s) * .05); transform-origin: 0 100%; transform: rotate(-13deg);
                        animation: lean .9s 1.15s cubic-bezier(.5, 0, .6, 1) backwards; }
                .foot { display: flex; flex-wrap: wrap; gap: .25rem 1.5rem; justify-content: center; min-height: 3.5rem; align-items: center; padding: .75rem 1.5rem;
                        border-top: .625rem solid light-dark(#cfd4db, #2f363e); font-size: .875rem; }
                @media (prefers-color-scheme: dark) { .books { filter: brightness(.86); } }
                @keyframes put { from { opacity: 0; transform: translateY(-1.75rem); } }
                @keyframes lean { from { transform: none; } 60% { transform: rotate(-13deg); } 78% { transform: rotate(-11.4deg); } }
                @media (prefers-reduced-motion: reduce) { .book { animation: none; } .provider { transition: none; } }
        """;
}
