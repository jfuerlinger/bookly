namespace Bookly.Ui.Services;

/// <summary>Frame for pages that must work without a login and therefore without the files of the application.</summary>
internal static class PlainPage
{
    /// <param name="body">Finished HTML; the caller has encoded everything that comes from outside.</param>
    /// <param name="style">Additional CSS for pages with a look of their own.</param>
    public static string Render(string title, string body, string style = "") => $$"""
        <!DOCTYPE html>
        <html lang="de-AT">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{title}} – Bookly</title>
            <link rel="icon" type="image/svg+xml" href="/favicon.svg">
            <style>
                :root { color-scheme: light dark; }
                body { max-width: 46rem; margin: 0 auto; padding: 1.5rem 1.25rem 4rem; font: 1rem/1.6 system-ui, sans-serif;
                       color: light-dark(#2b3038, #dde1e6); background: light-dark(#f6f7f8, #15181c); overflow-wrap: break-word; }
                h1, h2 { line-height: 1.2; }
                h1 { font-size: clamp(1.5rem, 7.5vw, 2rem); }
                h2 { margin-top: 2.5rem; }
                a { color: light-dark(#46587a, #b0bfd8); }
                li + li { margin-top: .5rem; }
                table { width: 100%; border-collapse: collapse; }
                th, td { padding: .6rem .75rem .6rem 0; border-bottom: 1px solid light-dark(#dcdfe4, #2f363e); text-align: left; vertical-align: top;
                         overflow-wrap: anywhere; hyphens: auto; }
                .button { display: inline-block; margin: .25rem .5rem .25rem 0; padding: .75rem 1.5rem; border: 0; border-radius: 2rem;
                          font: inherit; font-weight: 600; text-decoration: none; color: #fff; background: #4a5d80; cursor: pointer; }
                .button.secondary { color: light-dark(#46587a, #b0bfd8); background: light-dark(#eceef1, #20252b); }
                .muted { color: light-dark(#5d6470, #9aa3ad); }
                .error { color: light-dark(#a33a4a, #e6a9b1); }
        {{style}}
            </style>
        </head>
        <body>
        <main>
        {{body}}
        </main>
        </body>
        </html>
        """;
}
