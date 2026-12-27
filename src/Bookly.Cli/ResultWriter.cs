using System.Globalization;
using System.Text;
using System.Text.Json;
using Bookly.Client;
using Bookly.Client.Verbs;
using Bookly.Contracts;

namespace Bookly.Cli;

internal enum OutputFormat
{
    Table,
    Json,
    Csv,
}

internal static class ResultWriter
{
    private const int MaxColumnWidth = 40;

    public static string Format(object result, OutputFormat format) => format switch
    {
        OutputFormat.Json => Json(result),
        OutputFormat.Csv => Csv(result),
        _ => Table(result),
    };

    private static string Json(object result) => JsonSerializer.Serialize(result, result.GetType(), BooklyJson.Options);

    private static string Table(object result) => result switch
    {
        PagedResult<BookDto> { Items.Count: 0 } => "Keine Bücher gefunden.",
        PagedResult<AuthorDto> { Items.Count: 0 } => "Keine Autoren gefunden.",
        PagedResult<BookDto> page => Grid(
            ["Id", "ISBN", "Titel", "Autoren", "Status"],
            page.Items.Select(b => new[] { Text(b.Id), b.NormalizedIsbn ?? "", b.Title, string.Join(", ", b.Authors), Text(b.Status) }))
            + Count(page.Items.Count, page.TotalCount),
        PagedResult<AuthorDto> page => Grid(
            ["Id", "Name", "Bücher"],
            page.Items.Select(a => new[] { Text(a.Id), a.Name, Text(a.BookCount) }))
            + Count(page.Items.Count, page.TotalCount),
        AddedBook added => (added.AlreadyExisted ? "Schon in der Bibliothek:\n" : "") + Table(added.Book),
        BookDto book => Fields(BookFields(book)),
        AuthorDto author => Fields([("Id", author.Id), ("Name", author.Name), ("Bücher", author.BookCount)]),
        LibraryStatsDto stats => Fields(StatsFields(stats)),
        ImportResult import => Fields(
            [("Importiert", import.Imported), ("Übersprungen", import.Skipped), ("Ungültig", import.Invalid)]),
        DeletedEntry deleted => $"Eintrag {deleted.DeletedId} gelöscht.",
        _ => Json(result),
    };

    private static string Csv(object result) => result switch
    {
        PagedResult<BookDto> page => CsvLines(BookFields, page.Items),
        AddedBook added => CsvLines(BookFields, [added.Book]),
        BookDto book => CsvLines(BookFields, [book]),
        PagedResult<AuthorDto> page => CsvLines(AuthorFields, page.Items),
        AuthorDto author => CsvLines(AuthorFields, [author]),
        _ => throw new CliException("CSV gibt es nur für Bücher und Autoren. Bitte --output json verwenden."),
    };

    private static List<(string Name, object? Value)> AuthorFields(AuthorDto author) =>
        [("Id", author.Id), ("Name", author.Name), ("Bücher", author.BookCount)];

    private static List<(string Name, object? Value)> BookFields(BookDto book) =>
    [
        ("Id", book.Id),
        ("Titel", book.Title),
        ("Untertitel", book.Subtitle),
        ("Autoren", string.Join("; ", book.Authors)),
        ("ISBN", book.NormalizedIsbn),
        ("Verlag", book.Publisher),
        ("Erschienen", book.PublishedOn),
        ("Sprache", book.Language),
        ("Seiten", book.PageCount),
        ("Status", book.Status),
        ("Bewertung", book.Rating),
        ("Begonnen", book.StartedOn),
        ("Fertig", book.FinishedOn),
        ("Verliehen an", book.LentTo),
        ("Verliehen am", book.LentOn),
        ("Notizen", book.Notes),
        ("Beschreibung", book.Description),
        ("Quelle", book.MetadataSource),
    ];

    private static List<(string Name, object? Value)> StatsFields(LibraryStatsDto stats) =>
    [
        ("Bücher im Besitz", stats.OwnedBooks),
        ("Ungelesen", stats.Unread),
        ("Lese ich", stats.Reading),
        ("Gelesen", stats.Finished),
        ("Merkliste", stats.Wishlist),
        ("Verliehen", stats.Lent),
        ("Heuer gelesen", stats.FinishedThisYear),
        ("Seiten heuer", stats.PagesReadThisYear),
        ("Bewertung im Schnitt", stats.AverageRating is { } average ? Math.Round(average, 1) : null),
        ("Häufigste Autoren", string.Join(", ", stats.TopAuthors.Select(a => $"{a.Name} ({a.Count})"))),
        ("Gelesen pro Monat", string.Join(", ", stats.FinishedPerMonth.Where(m => m.Count > 0).Select(m => $"{m.Month:00}/{m.Year}: {m.Count}"))),
    ];

    private static string Count(int shown, int total) =>
        shown == total ? $"\nGesamt: {total}" : $"\n{shown} von {total}, weiter mit --skip und --take";

    private static string Fields(List<(string Name, object? Value)> fields)
    {
        var filled = fields.Select(f => (f.Name, Value: Text(f.Value))).Where(f => f.Value.Length > 0).ToList();
        var width = filled.Max(f => f.Name.Length);
        return string.Join('\n', filled.Select(f => $"{f.Name.PadRight(width)}  {f.Value}"));
    }

    private static string Grid(string[] headers, IEnumerable<string[]> items)
    {
        var rows = items.Select(r => r.Select(Shorten).ToArray()).ToList();
        var widths = headers.Select((h, i) => Math.Max(h.Length, rows.Max(r => r[i].Length))).ToArray();
        var line = string.Join("  ", widths.Select(w => new string('─', w)));
        return string.Join('\n', [Row(headers), line, .. rows.Select(Row)]);

        string Row(string[] cells) => string.Join("  ", cells.Select((c, i) => c.PadRight(widths[i]))).TrimEnd();
    }

    private static string Shorten(string value)
    {
        var line = value.ReplaceLineEndings(" ");
        return line.Length > MaxColumnWidth ? line[..(MaxColumnWidth - 1)] + "…" : line;
    }

    private static string CsvLines<T>(Func<T, List<(string Name, object? Value)>> fields, IReadOnlyList<T> items)
    {
        var csv = new StringBuilder();
        foreach (var row in items.Select(fields))
        {
            if (csv.Length == 0)
                csv.AppendJoin(',', row.Select(f => f.Name)).Append('\n');
            csv.AppendJoin(',', row.Select(f => Escape(Text(f.Value)))).Append('\n');
        }
        return csv.ToString().TrimEnd('\n');
    }

    private static string Escape(string value)
    {
        // Spreadsheets run cells that start like a formula, and titles come from external catalogs.
        if (value.Length > 0 && "=+-@\t".Contains(value[0]))
            value = "'" + value;
        return value.AsSpan().IndexOfAny(",\"\n\r") >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static string Text(object? value) => value switch
    {
        null => "",
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}
