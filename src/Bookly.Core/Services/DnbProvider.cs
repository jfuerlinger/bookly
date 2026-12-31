using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bookly.Core.Models;

namespace Bookly.Core.Services;

/// <summary>
/// Catalog of the German National Library (SRU, MARC 21, free and without registration).
/// It knows practically every book from a German-language publisher and many foreign ones, but has no
/// descriptions and no reusable covers; the other providers fill those in.
/// </summary>
public sealed partial class DnbProvider(HttpClient httpClient) : IBookMetadataProvider
{
    private const string GermanIsbnPrefix = "9783";
    private static readonly XNamespace Marc = "http://www.loc.gov/MARC21/slim";

    // MARC uses the bibliographic ISO 639-2 codes, everything else in Bookly two letters.
    private static readonly Dictionary<string, string> Languages = new()
    {
        ["ger"] = "de", ["eng"] = "en", ["fre"] = "fr", ["ita"] = "it", ["spa"] = "es",
    };

    public string SourceName => "DNB";

    /// <summary>Foreign books are often only listed with the raw data of the book trade, so others go first there.</summary>
    public bool KnowsBest(string isbn) => isbn.StartsWith(GermanIsbnPrefix, StringComparison.Ordinal);

    public async Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default)
    {
        var url = "https://services.dnb.de/sru/dnb?version=1.1&operation=searchRetrieve"
            + $"&query=NUM%3D{isbn}&recordSchema=MARC21-xml&maximumRecords=5";
        await using var stream = await httpClient.GetStreamAsync(url, cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);

        // The number index also covers other identifiers, so the ISBN itself has to match.
        var record = document.Descendants(Marc + "record").FirstOrDefault(r =>
            Values(r, "020", "a").Concat(Values(r, "020", "9")).Any(v => v.Replace("-", "").StartsWith(isbn, StringComparison.Ordinal)));

        return record is null ? null : Map(record, isbn);
    }

    private BookMetadata? Map(XElement record, string isbn)
    {
        if (Value(record, "245", "a") is not { } title)
            return null;

        // The book trade lists "Pragmatic Programmer, The: Your journey to mastery"
        title = TrailingArticle().Replace(title, "$2 $1");

        // Volumes of a series carry their own title in $p
        if (Value(record, "245", "p") is { } part)
            title = $"{title}: {part}";

        var date = Value(record, "264", "c") ?? Value(record, "260", "c");
        var year = YearPattern().Match(date ?? "");
        var pages = PagesPattern().Match(Value(record, "300", "a") ?? "");

        return new BookMetadata
        {
            Isbn13 = isbn,
            Title = title,
            Subtitle = Value(record, "245", "b"),
            Authors = Authors(record),
            Publisher = Value(record, "264", "b") ?? Value(record, "260", "b"),
            PublishedOn = year.Success ? new DateOnly(int.Parse(year.Value), 1, 1) : null,
            Language = Languages.GetValueOrDefault(Value(record, "041", "a") ?? ""),
            PageCount = pages.Success ? int.Parse(pages.Groups[1].Value) : null,
            Genres = GenreMapper.FromDnb(
                Values(record, "653", "a"),
                Values(record, "655", "a"),
                Values(record, "082", "a").Concat(Values(record, "083", "a"))
                    .Concat(Fields(record, "084").Where(f => Subfields(f, "2").Any(s => s is "sdnb" or "ddc")).SelectMany(f => Subfields(f, "a"))),
                Value(record, "245", "b")),
            Source = SourceName,
        };
    }

    /// <summary>Only authors, not translators or illustrators; "Ende, Michael" becomes "Michael Ende".</summary>
    private static List<string> Authors(XElement record) =>
    [
        .. Fields(record, "100").Concat(Fields(record, "700"))
            .Where(f => Subfields(f, "4").Contains("aut"))
            .Select(f => Subfields(f, "a").FirstOrDefault())
            .OfType<string>()
            .Select(name => name.Split(", ", 2) is [var last, var first] ? $"{first} {last}" : name)
            .Distinct(),
    ];

    private static IEnumerable<XElement> Fields(XElement record, string tag) =>
        record.Elements(Marc + "datafield").Where(f => (string?)f.Attribute("tag") == tag);

    private static IEnumerable<string> Subfields(XElement field, string code) =>
        field.Elements(Marc + "subfield")
            .Where(s => (string?)s.Attribute("code") == code)
            // Non-sorting articles are wrapped in control characters
            .Select(s => ControlCharacters().Replace(s.Value, "").Trim())
            .Where(v => v.Length > 0);

    private static IEnumerable<string> Values(XElement record, string tag, string code) =>
        Fields(record, tag).SelectMany(f => Subfields(f, code));

    private static string? Value(XElement record, string tag, string code) => Values(record, tag, code).FirstOrDefault();

    [GeneratedRegex(@"^([^:]+), (The|An?)(?=:|$)")]
    private static partial Regex TrailingArticle();

    [GeneratedRegex(@"\p{Cc}")]
    private static partial Regex ControlCharacters();

    [GeneratedRegex(@"\b(1[5-9]|20)[0-9]{2}\b")]
    private static partial Regex YearPattern();

    [GeneratedRegex(@"\b([0-9]{1,5}) (?:S\.|Seiten)")]
    private static partial Regex PagesPattern();
}
