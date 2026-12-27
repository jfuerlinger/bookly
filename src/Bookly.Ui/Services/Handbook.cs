using System.Reflection;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Net.Http.Headers;

namespace Bookly.Ui.Services;

internal sealed record HandbookPage(string Title, string Html);

/// <summary>The user manual from docs/benutzerhandbuch, turned from Markdown into HTML once.</summary>
internal static class Handbook
{
    public const string Path = "hilfe";
    private const string ResourcePrefix = "handbook/";
    private const string PicturePrefix = "handbook-pictures/";
    private const string Overview = "README";

    private static readonly Assembly Assembly = typeof(Handbook).Assembly;

    // The same heading anchors as on GitHub, so links work in both places
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .Build();

    private static readonly Lazy<IReadOnlyDictionary<string, HandbookPage>> LazyPages = new(LoadAll);

    /// <summary>All pages by chapter name; the overview has an empty name.</summary>
    public static IReadOnlyDictionary<string, HandbookPage> Pages => LazyPages.Value;

    public static void MapHandbookPictures(this IEndpointRouteBuilder routes)
    {
        // Changes with every build, so a new version shows new pictures at once
        var version = new EntityTagHeaderValue($"\"{Assembly.ManifestModule.ModuleVersionId:N}\"");

        routes.MapGet($"/{Path}/bilder/{{name}}", (string name, HttpContext context) =>
        {
            if (Assembly.GetManifestResourceStream(PicturePrefix + name) is not { } picture)
            {
                context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "private, no-cache";
            return Results.Stream(picture, "image/png", entityTag: version);
        });
    }

    private static Dictionary<string, HandbookPage> LoadAll() =>
        Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .ToDictionary(
                name => ChapterName(name[ResourcePrefix.Length..]),
                name =>
                {
                    using var reader = new StreamReader(Assembly.GetManifestResourceStream(name)!);
                    return Render(ChapterName(name[ResourcePrefix.Length..]), reader.ReadToEnd());
                },
                StringComparer.OrdinalIgnoreCase);

    internal static HandbookPage Render(string chapter, string markdown)
    {
        var document = Markdown.Parse(markdown, Pipeline);

        foreach (var link in document.Descendants<LinkInline>().Where(l => !l.IsImage && l.Url is not null))
        {
            if (Uri.TryCreate(link.Url, UriKind.Absolute, out _))
            {
                link.GetAttributes().AddProperty("target", "_blank");
                link.GetAttributes().AddProperty("rel", "noopener");
            }
            else
            {
                link.Url = PageUrl(chapter, link.Url!);
            }
        }

        var title = document.Descendants<HeadingBlock>().FirstOrDefault(h => h.Level == 1)?.Inline is { } heading
            ? string.Concat(heading.Descendants<LiteralInline>())
            : "Hilfe";
        // Replaced in the HTML, because some pictures are HTML in the Markdown already
        var html = document.ToHtml(Pipeline).Replace("src=\"bilder/", $"src=\"{Path}/bilder/", StringComparison.Ordinal);
        return new HandbookPage(title, html);
    }

    /// <summary>"scannen.md#kamera" becomes "hilfe/scannen#kamera", relative to the base address of the application.</summary>
    private static string PageUrl(string chapter, string url)
    {
        var parts = url.Split('#', 2);
        var target = parts[0].Length == 0 ? chapter : ChapterName(parts[0]);
        return (target.Length == 0 ? Path : $"{Path}/{target}") + (parts.Length == 2 ? $"#{parts[1]}" : "");
    }

    private static string ChapterName(string file)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(file);
        return name == Overview ? "" : name;
    }
}
