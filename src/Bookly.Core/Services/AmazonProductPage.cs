using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bookly.Core.Isbn;
using Bookly.Core.Models;

namespace Bookly.Core.Services;

/// <summary>The parts of a German Amazon product page that Bookly uses.</summary>
internal sealed partial class AmazonProductPage
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly Dictionary<string, string> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Deutsch"] = "de", ["Englisch"] = "en", ["Französisch"] = "fr", ["Italienisch"] = "it", ["Spanisch"] = "es",
    };

    private readonly IDocument _document;
    private readonly Dictionary<string, string> _details;

    private AmazonProductPage(IDocument document)
    {
        _document = document;
        _details = ReadDetails(document);
        Title = Text(document.QuerySelector("#productTitle"));
    }

    public string? Title { get; }

    public static AmazonProductPage Parse(string html) => new(new HtmlParser().ParseDocument(html));

    /// <summary>Amazon sometimes shows another edition, so the page has to name the ISBN itself.</summary>
    public bool IsAbout(string isbn, string isbn10) =>
        Detail("ISBN-13") is { } isbn13
            ? IsbnValidator.Sanitize(isbn13) == isbn || isbn == isbn10 && IsbnValidator.ConvertIsbn13ToIsbn10(IsbnValidator.Sanitize(isbn13)) == isbn10
            : Detail("ISBN-10") is { } shown && IsbnValidator.Sanitize(shown) == isbn10;

    /// <summary>The ISBN the page names, as 13 digits. Null for everything that is no book.</summary>
    public string? Isbn13 =>
        new[] { Detail("ISBN-13"), Detail("ISBN-10") }
            .Select(IsbnValidator.Validate)
            .FirstOrDefault(v => v.IsValid)?.NormalizedIsbn;

    public BookMetadata ToMetadata(string isbn, string? isbn10, string source)
    {
        // "Verlag; 2. Edition (5. März 2024)"
        var publisher = Detail("Herausgeber");
        var cover = Cover();

        return new BookMetadata
        {
            Isbn10 = isbn10,
            Isbn13 = isbn.Length == 13 ? isbn : IsbnValidator.ConvertIsbn10ToIsbn13(isbn),
            Title = Title!,
            Authors = Authors(),
            Publisher = publisher is null ? null : NullIfEmpty(PublisherSuffix().Replace(publisher, "")),
            PublishedOn = Date(Detail("Erscheinungstermin")) ?? Date(publisher),
            Language = Languages.GetValueOrDefault(Detail("Sprache") ?? ""),
            PageCount = PageCount(),
            Description = Description(),
            CoverSmallUrl = cover is null ? null : $"{cover}._SY160_.jpg",
            CoverMediumUrl = cover is null ? null : $"{cover}._SY466_.jpg",
            CoverLargeUrl = cover is null ? null : $"{cover}._SL1000_.jpg",
            Source = source,
        };
    }

    private static Dictionary<string, string> ReadDetails(IDocument document)
    {
        var details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var label in document.QuerySelectorAll("#detailBullets_feature_div .a-text-bold"))
            Add(label, label.NextElementSibling);
        // Some pages show the same facts as a table
        foreach (var label in document.QuerySelectorAll("#productDetails_feature_div th, #prodDetails th"))
            Add(label, label.NextElementSibling);

        return details;

        void Add(IElement label, IElement? value)
        {
            if (Text(label)?.TrimEnd(':', ' ') is { Length: > 0 } key && Text(value) is { } text)
                details.TryAdd(key, text);
        }
    }

    private string? Detail(string label) => _details.GetValueOrDefault(label);

    private List<string> Authors() =>
    [
        .. _document.QuerySelectorAll("#bylineInfo .author")
            .Where(a => Text(a.QuerySelector(".contribution"))?.Contains("Autor", StringComparison.Ordinal) == true)
            .Select(a => Text(a.QuerySelector("a.a-link-normal, .contributorNameID")))
            .OfType<string>()
            .Distinct(),
    ];

    private int? PageCount() =>
        // The label is the binding ("Taschenbuch"), so the value decides.
        _details.Values.Select(v => PagesPattern().Match(v)).FirstOrDefault(m => m.Success) is { } match
        && int.TryParse(match.Groups[1].Value.Replace(".", ""), out var pages) ? pages : null;

    private static DateOnly? Date(string? text) =>
        text is not null && DatePattern().Match(text) is { Success: true } match
        && DateOnly.TryParseExact(match.Value, "d. MMMM yyyy", German, DateTimeStyles.None, out var date) ? date : null;

    private string? Description()
    {
        var container = _document.QuerySelector("#bookDescription_feature_div .a-expander-content")
            ?? _document.QuerySelector("#bookDescription_feature_div");
        if (container is null)
            return null;

        foreach (var hidden in container.QuerySelectorAll("script, style").ToList())
            hidden.Remove();
        // Line breaks of the source are only spaces, those of the markup are wanted.
        const char lineBreak = '\u2028';
        foreach (var element in container.QuerySelectorAll("br, p, li, div").ToList())
            element.After(_document.CreateTextNode(lineBreak.ToString()));

        var lines = container.TextContent.Split(lineBreak).Select(Normalize).Where(l => l.Length > 0);
        return NullIfEmpty(string.Join('\n', lines));
    }

    /// <summary>Address of the cover without size and ending; other images such as placeholders are ignored.</summary>
    private string? Cover()
    {
        var image = _document.QuerySelector("#landingImage, #imgBlkFront, #ebooksImgBlkFront");
        if (image is null)
            return null;

        return new[] { "data-old-hires", "data-a-dynamic-image", "src" }
            .Select(name => ImagePattern().Match(image.GetAttribute(name) ?? ""))
            .FirstOrDefault(m => m.Success)?.Groups[1].Value;
    }

    private static string? Text(IElement? element) => NullIfEmpty(Normalize(element?.TextContent ?? ""));

    private static string Normalize(string text) =>
        Whitespace().Replace(DirectionMarks().Replace(text, ""), " ").Trim();

    private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\p{Cf}")]
    private static partial Regex DirectionMarks();

    [GeneratedRegex(@"\s*(?:;.*|\([^()]*[0-9]{4}\))$")]
    private static partial Regex PublisherSuffix();

    [GeneratedRegex(@"[0-9]{1,2}\. \p{L}+ [0-9]{4}")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"^([0-9.]{1,6}) Seiten$")]
    private static partial Regex PagesPattern();

    [GeneratedRegex(@"(https://m\.media-amazon\.com/images/I/[A-Za-z0-9+%-]+)\.(?:_[A-Za-z0-9,_-]+_\.)?jpg")]
    private static partial Regex ImagePattern();
}
