using System.Net;
using System.Reflection;
using System.Text;
using Markdig;
using Microsoft.AspNetCore.Diagnostics;

namespace Bookly.Ui.Services;

/// <summary>Who runs this Bookly. Only known where it runs, so nothing of it belongs in the repository.</summary>
public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    public string? Name { get; set; }
    public string? Place { get; set; }
    public string? Email { get; set; }
    /// <summary>After how many weeks the last backup with deleted data is gone.</summary>
    public int BackupWeeks { get; set; } = 4;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Place) && !string.IsNullOrWhiteSpace(Email);
}

/// <summary>
/// Imprint and privacy policy. Everybody may read them without a login, therefore they are plain pages
/// that need nothing else of the application.
/// </summary>
internal static class LegalPages
{
    public const string Imprint = "impressum";
    public const string Privacy = "datenschutz";

    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UsePipeTables().UseSoftlineBreakAsHardlineBreak().Build();

    public static void MapLegalPages(this IEndpointRouteBuilder routes, LegalOptions options)
    {
        foreach (var (path, title) in new[] { (Imprint, "Impressum"), (Privacy, "Datenschutz") })
        {
            var page = options.IsConfigured ? Render(path, title, options) : null;
            routes.MapGet($"/{path}", (HttpContext context) =>
            {
                if (page is not null)
                    return Results.Text(page, "text/html", Encoding.UTF8);

                // The "not found" page needs a login
                context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
                return Results.Text("Für dieses Bookly sind keine Angaben hinterlegt.", statusCode: StatusCodes.Status404NotFound);
            }).AllowAnonymous();
        }
    }

    private static string Render(string path, string title, LegalOptions options)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream($"legal/{path}.md")!);
        var markdown = reader.ReadToEnd()
            .Replace("{Name}", WebUtility.HtmlEncode(options.Name), StringComparison.Ordinal)
            .Replace("{Place}", WebUtility.HtmlEncode(options.Place), StringComparison.Ordinal)
            .Replace("{Email}", WebUtility.HtmlEncode(options.Email), StringComparison.Ordinal)
            .Replace("{BackupWeeks}", $"{options.BackupWeeks}", StringComparison.Ordinal);

        return $$"""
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
                </style>
            </head>
            <body>
            <p><a href="./">Zu Bookly</a></p>
            <main>
            {{Markdown.ToHtml(markdown, Pipeline)}}
            </main>
            </body>
            </html>
            """;
    }
}
