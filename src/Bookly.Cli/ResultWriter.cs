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
        PagedResult<SharedBookDto> { Items.Count: 0 } => "Keine veröffentlichten Bücher gefunden.",
        PagedResult<SharedBookDto> page => Grid(
            ["Id", "Titel", "Autoren", "Von", "km", "Verliehen"],
            page.Items.Select(b => new[]
            {
                Text(b.Id), b.Title, string.Join(", ", b.Authors), $"{b.OwnerName} ({b.OwnerId})", Text(b.DistanceKm), b.IsLent ? "ja" : "",
            }))
            + Count(page.Items.Count, page.TotalCount),
        PagedResult<RecommendationDto> { Items.Count: 0 } => "Noch keine Empfehlungen. Bewerte ein paar Bücher oder vergrößere den Umkreis.",
        PagedResult<RecommendationDto> page => Grid(
            ["Id", "Titel", "Autoren", "Von", "km", "Warum"],
            page.Items.Select(r => new[]
            {
                Text(r.Book.Id), r.Book.Title, string.Join(", ", r.Book.Authors), $"{r.Book.OwnerName} ({r.Book.OwnerId})",
                Text(r.Book.DistanceKm), r.Reason,
            }))
            + Count(page.Items.Count, page.TotalCount),
        PagedResult<PersonDto> { Items.Count: 0 } => "Niemanden gefunden.",
        PagedResult<PersonDto> page => People(page.Items) + Count(page.Items.Count, page.TotalCount),
        List<PersonDto> { Count: 0 } => "Noch keine Freunde und keine offenen Anfragen.",
        List<PersonDto> people => People(people),
        List<BlockedPersonDto> { Count: 0 } => "Deine Sperrliste ist leer.",
        List<BlockedPersonDto> blocked => Grid(
            ["Id", "Name", "Gesperrt seit"], blocked.Select(b => new[] { Text(b.Id), b.Name, Time(b.BlockedAtUtc) })),
        List<PlaceDto> { Count: 0 } => "Keinen Ort gefunden.",
        List<PlaceDto> places => Grid(
            ["Ort", "Region", "Land", "Breite", "Länge"],
            places.Select(p => new[] { p.Name, p.Region ?? "", p.Country ?? "", Text(p.Latitude), Text(p.Longitude) })),
        List<ConversationDto> { Count: 0 } => "Noch keine Chats.",
        List<ConversationDto> chats => Grid(
            ["Id", "Name", "Neu", "Zuletzt", "Nachricht"],
            chats.Select(c => new[]
            {
                Text(c.PersonId), c.PersonName, c.UnreadCount == 0 ? "" : Text(c.UnreadCount), Time(c.LastMessage.SentAtUtc), c.LastMessage.Text,
            })),
        PagedResult<MessageDto> { Items.Count: 0 } => "Noch keine Nachrichten.",
        PagedResult<MessageDto> page => string.Join('\n', page.Items.Select(Line)) + Count(page.Items.Count, page.TotalCount),
        MessageDto message => Line(message),
        MarkedAsRead read => $"Als gelesen markiert: {read.Count}",
        VisibilityResult visibility => $"Geänderte Bücher: {visibility.Changed}",
        BlockedPersonDto blocked => $"{blocked.Name} ({blocked.Id}) ist gesperrt.",
        ReportReceipt => "Danke, die Meldung ist beim Betreiber.",
        List<ReportDto> { Count: 0 } => "Keine offenen Meldungen.",
        List<ReportDto> reports => string.Join("\n\n", reports.Select(r => Fields(
        [
            ("Id", r.Id), ("Gemeldet", $"{r.PersonName} ({r.PersonId}){(r.IsSuspended ? ", Konto gesperrt" : "")}"),
            ("Von", r.ReportedBy), ("Am", Time(r.CreatedAtUtc)), ("Grund", r.Reason), ("Text", r.Text), ("Nachrichten", r.Messages),
        ]))),
        List<SuspendedPersonDto> { Count: 0 } => "Keine gesperrten Konten.",
        List<SuspendedPersonDto> suspended => Grid(
            ["Id", "Name", "Gesperrt seit"], suspended.Select(s => new[] { Text(s.Id), s.Name, Time(s.SuspendedAtUtc) })),
        SuspendedPersonDto suspended => $"Das Konto von {Printable(suspended.Name)} ({suspended.Id}) ist gesperrt.",
        PersonDto person => Fields(
        [
            ("Id", person.Id), ("Name", person.Name), ("Beziehung", Label(person.Relationship)),
            ("Entfernung km", person.DistanceKm), ("Bücher", person.PublishedBooks),
        ]),
        ProfileDto profile => Fields(
        [
            ("Id", profile.Id),
            ("Name", profile.Name ?? "(keiner, für andere unsichtbar)"),
            ("Standort", profile.Location is { } l ? $"{l.Place} ({Text(l.Latitude)}, {Text(l.Longitude)})".Trim() : "(keiner)"),
            ("Ungelesen", profile.UnreadMessages),
            ("Anfragen", profile.FriendRequests),
            ("Meldungen", profile.IsOperator ? profile.OpenReports : null),
            ("Willkommenstour", profile.ShowWelcomeTour ? "beim nächsten Öffnen der Website" : null),
        ]),
        SharedBookDto book => Fields(
        [
            ("Id", book.Id), ("Titel", book.Title), ("Untertitel", book.Subtitle), ("Autoren", string.Join("; ", book.Authors)),
            ("ISBN", book.Isbn), ("Verlag", book.Publisher), ("Erschienen", book.PublishedOn), ("Sprache", book.Language),
            ("Genres", GenreText(book.Genres)), ("Seiten", book.PageCount), ("Von", $"{book.OwnerName} ({book.OwnerId})"), ("Entfernung km", book.DistanceKm),
            ("Verliehen", book.IsLent ? "ja" : "nein"), ("Beschreibung", book.Description),
        ]),
        AddedBook added => (added.AlreadyExisted ? "Schon in der Bibliothek:\n" : "") + Table(added.Book),
        BookDto book => Fields(BookFields(book)),
        AuthorDto author => Fields([("Id", author.Id), ("Name", author.Name), ("Bücher", author.BookCount)]),
        TasteDto { RatedBooks: 0 } => "Noch nichts bewertet. Sterne vergibst du mit „bookly book rate“.",
        TasteDto taste => Taste(taste),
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
        ("Genres", GenreText(book.Genres)),
        ("Status", book.Status),
        ("Bewertung", book.Rating),
        ("Begonnen", book.StartedOn),
        ("Fertig", book.FinishedOn),
        ("Verliehen an", book.LentTo),
        ("Verliehen am", book.LentOn),
        ("Veröffentlicht", book.IsPublished ? "ja" : "nein"),
        ("Notizen", book.Notes),
        ("Beschreibung", book.Description),
        ("Quelle", book.MetadataSource),
    ];

    private static string GenreText(IEnumerable<Genre> genres) => string.Join("; ", genres.Select(g => g.Label()));

    private static string Taste(TasteDto taste) =>
        $"Bewertete Bücher: {taste.RatedBooks}, gelesen ohne Bewertung: {taste.UnratedBooks}\n\n"
        + Grid(
            ["Genre oder Autor", "Bücher", "Sterne im Schnitt"],
            taste.Genres.Select(g => (Name: g.Genre.Label(), g.RatedBooks, g.AverageRating))
                .Concat(taste.Authors.Select(a => (a.Name, a.RatedBooks, a.AverageRating)))
                .Select(t => new[] { t.Name, Text(t.RatedBooks), Text(Math.Round(t.AverageRating, 1)) }));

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

    private static string People(IReadOnlyList<PersonDto> people) => Grid(
        ["Id", "Name", "Beziehung", "km", "Bücher"],
        people.Select(p => new[] { Text(p.Id), p.Name, Label(p.Relationship), Text(p.DistanceKm), Text(p.PublishedBooks) }));

    private static string Label(Relationship relationship) => relationship switch
    {
        Relationship.Friend => "Freund",
        Relationship.RequestSent => "angefragt",
        Relationship.RequestReceived => "möchte dein Freund sein",
        _ => "",
    };

    private static string Line(MessageDto message) =>
        $"{Time(message.SentAtUtc)}  {(message.FromMe ? "Ich" : "Antwort")}: {Printable(message.Text)}";

    private static string Time(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Texts of others must not control the terminal.</summary>
    private static string Printable(string value) =>
        string.Concat(value.Where(c => c == '\n' || !char.IsControl(c)));

    private static string Count(int shown, int total) =>
        shown == total ? $"\nGesamt: {total}" : $"\n{shown} von {total}, weiter mit --skip und --take";

    private static string Fields(List<(string Name, object? Value)> fields)
    {
        var filled = fields.Select(f => (f.Name, Value: Text(f.Value))).Where(f => f.Value.Length > 0).ToList();
        var width = filled.Max(f => f.Name.Length);
        return string.Join('\n', filled.Select(f => $"{f.Name.PadRight(width)}  {Printable(f.Value)}"));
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
        var line = Printable(value.ReplaceLineEndings(" "));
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
