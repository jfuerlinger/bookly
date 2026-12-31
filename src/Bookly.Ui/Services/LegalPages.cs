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
/// Imprint, privacy policy, terms and contact. Everybody may read them without a login, therefore they are plain pages
/// that need nothing else of the application.
/// </summary>
internal static class LegalPages
{
    public const string Imprint = "impressum";
    public const string Privacy = "datenschutz";
    public const string Terms = "nutzungsbedingungen";
    public const string Support = "kontakt";

    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UsePipeTables().UseSoftlineBreakAsHardlineBreak().Build();

    public static void MapLegalPages(this IEndpointRouteBuilder routes, LegalOptions options, bool hasApple)
    {
        foreach (var (path, title) in new[]
                 {
                     (Imprint, "Impressum"), (Privacy, "Datenschutz"), (Terms, "Nutzungsbedingungen"), (Support, "Hilfe und Kontakt"),
                 })
        {
            var page = options.IsConfigured ? Render(path, title, options, hasApple) : null;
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

    private static string Render(string path, string title, LegalOptions options, bool hasApple)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream($"legal/{path}.md")!);
        // Lines that start with "{Apple}" only apply where people can sign in with Apple
        var lines = reader.ReadToEnd().Split('\n').Where(line => hasApple || !line.StartsWith("{Apple}", StringComparison.Ordinal));
        var markdown = string.Join('\n', lines)
            .Replace("{Apple}", "", StringComparison.Ordinal)
            .Replace("{Name}", WebUtility.HtmlEncode(options.Name), StringComparison.Ordinal)
            .Replace("{Place}", WebUtility.HtmlEncode(options.Place), StringComparison.Ordinal)
            .Replace("{Email}", WebUtility.HtmlEncode(options.Email), StringComparison.Ordinal)
            .Replace("{BackupWeeks}", $"{options.BackupWeeks}", StringComparison.Ordinal);

        return PlainPage.Render(title, $"<p><a href=\"./\">Zu Bookly</a></p>\n{Markdown.ToHtml(markdown, Pipeline)}");
    }
}
