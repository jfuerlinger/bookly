namespace Bookly.Ui.Services;

/// <summary>Frame for pages that must work without a login and therefore without the files of the application.</summary>
internal static class PlainPage
{
    /// <param name="body">Finished HTML; the caller has encoded everything that comes from outside.</param>
    public static string Render(string title, string body) => $$"""
        <!DOCTYPE html>
        <html lang="de-AT">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{title}} – Bookly</title>
            <style>
                :root { color-scheme: light dark; }
                body { max-width: 46rem; margin: 0 auto; padding: 1.5rem 1.25rem 4rem; font: 1rem/1.6 system-ui, sans-serif;
                       color: light-dark(#2c2f31, #e6e9eb); background: light-dark(#f5f7f9, #101416); overflow-wrap: break-word; }
                h1, h2 { line-height: 1.2; }
                h2 { margin-top: 2.5rem; }
                a { color: light-dark(#4a40e0, #a5a3ff); }
                li + li { margin-top: .5rem; }
                table { width: 100%; border-collapse: collapse; }
                th, td { padding: .6rem .75rem .6rem 0; border-bottom: 1px solid light-dark(#d9dde0, #2c3437); text-align: left; vertical-align: top;
                         overflow-wrap: anywhere; hyphens: auto; }
                .button { display: inline-block; margin: .25rem .5rem .25rem 0; padding: .75rem 1.5rem; border: 0; border-radius: 2rem;
                          font: inherit; font-weight: 600; text-decoration: none; color: #fff; background: #4a40e0; cursor: pointer; }
                .button.secondary { color: light-dark(#4a40e0, #a5a3ff); background: light-dark(#e9edf0, #1f2528); }
                .muted { color: light-dark(#595c5e, #a5abaf); }
                .error { color: light-dark(#b41340, #ff9db0); }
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
