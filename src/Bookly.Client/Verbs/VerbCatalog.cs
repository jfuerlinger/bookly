using System.Text.Json.Nodes;
using Bookly.Contracts;

namespace Bookly.Client.Verbs;

/// <summary>Result of adding by ISBN: a book the library already has is returned, not added twice.</summary>
public sealed record AddedBook(bool AlreadyExisted, BookDto Book);

public sealed record DeletedEntry(int DeletedId);

/// <summary>
/// Every function of the API as a verb. New endpoints belong here; a test fails until they are covered.
/// </summary>
public static partial class VerbCatalog
{
    private static readonly VerbParameter Id =
        new("id", "Nummer des Eintrags", VerbValueKind.Integer) { Required = true, Positional = true };

    private static readonly VerbParameter Skip = new("skip", "So viele Einträge überspringen", VerbValueKind.Integer);

    private static readonly VerbParameter Take =
        new("take", $"Höchstens so viele Einträge, bis {BookQuery.MaxPageSize}", VerbValueKind.Integer);

    private static readonly VerbParameter Status = Choice<ReadingStatus>(
        "status", "Lesestatus: ungelesen, lese ich, gelesen oder Merkliste");

    private static readonly VerbParameter Authors =
        new("authors", "Autor, mehrfach möglich") { OptionName = "author", Repeatable = true };

    private static readonly VerbParameter Title = new("title", "Titel");

    private static readonly VerbParameter[] Details =
    [
        new("subtitle", "Untertitel") { Clearable = true },
        Authors,
        new("publisher", "Verlag") { Clearable = true },
        new("publishedOn", "Erschienen am", VerbValueKind.Date) { Clearable = true },
        new("language", "Sprache, z. B. de") { Clearable = true },
        new("pageCount", "Seitenzahl", VerbValueKind.Integer) { Clearable = true },
        new("description", "Beschreibung") { Clearable = true },
        new("genres", $"Genre, mehrfach möglich, höchstens {Genres.MaxPerBook}", VerbValueKind.Choice)
        {
            OptionName = "genre", Repeatable = true, Choices = Enum.GetNames<Genre>(),
        },
        Status,
        new("rating", "Bewertung von 1 bis 5", VerbValueKind.Integer) { Clearable = true },
        new("notes", "Eigene Notizen") { Clearable = true },
        new("startedOn", "Lesebeginn", VerbValueKind.Date) { Clearable = true },
        new("finishedOn", "Fertig gelesen am", VerbValueKind.Date) { Clearable = true },
        new("lentTo", "Verliehen an; leer heißt zurückbekommen") { Clearable = true },
        new("lentOn", "Verliehen am", VerbValueKind.Date) { Clearable = true },
        new("isPublished", "Für andere Benutzer sichtbar; privat mit --published=false", VerbValueKind.Flag) { OptionName = "published" },
    ];

    public static IReadOnlyList<Verb> All => field ??=
    [
        new("book", "add-by-isbn", "Buch per ISBN anlegen, die Buchdaten kommen aus den Katalogen")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["IsbnScan"],
            Parameters =
            [
                new("isbn", "ISBN-10 oder ISBN-13, Trennzeichen erlaubt") { Required = true, Positional = true },
                Status,
                new("title", "Titel statt dem aus dem Katalog"),
                Authors with { Summary = "Autor statt dem aus dem Katalog, mehrfach möglich" },
            ],
            ExecuteAsync = async (api, input, ct) =>
            {
                var (book, created) = await api.PostOrFindAsync<BookDto>("isbn-scan", input.ToBody(), ct);
                return new AddedBook(!created, book);
            },
        },
        new("book", "add-from-amazon", "Buch über einen Link zu Amazon anlegen, die Buchdaten kommen aus den Katalogen")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["AddFromAmazon"],
            Parameters =
            [
                new("link", "Link zum Buch bei Amazon, auch ein kurzer wie https://amzn.eu/d/…") { Required = true, Positional = true },
                Status,
            ],
            ExecuteAsync = async (api, input, ct) =>
            {
                var (book, created) = await api.PostOrFindAsync<BookDto>("amazon-link", input.ToBody(), ct);
                return new AddedBook(!created, book);
            },
        },
        new("book", "add-manual", "Buch von Hand anlegen, auch ohne ISBN")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["AddBook"],
            Parameters =
            [
                Title with { Required = true, Positional = true },
                new("isbn", "ISBN, falls vorhanden"),
                .. Details,
            ],
            ExecuteAsync = async (api, input, ct) => await api.PostAsync<BookDto>("books", input.ToBody(), ct),
        },
        new("book", "list", "Bücher suchen, filtern und sortieren")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListBooks"],
            Parameters =
            [
                new("search", "Suchtext für Titel, Autor oder ISBN (10- oder 13-stellig, auch mit Bindestrichen)"),
                Status,
                new("lentOnly", "Nur verliehene Bücher", VerbValueKind.Flag) { OptionName = "lent" },
                new("publishedOnly", "Nur veröffentlichte Bücher", VerbValueKind.Flag) { OptionName = "published" },
                new("unratedOnly", "Nur gelesene Bücher ohne Bewertung", VerbValueKind.Flag) { OptionName = "unrated" },
                Choice<BookSort>("sort", "Sortierung"),
                Skip,
                Take,
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<BookDto>>("books" + input.ToQueryString(), ct),
        },
        new("book", "get", "Ein Buch mit allen Angaben anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetBook"],
            Parameters = [Id],
            ExecuteAsync = async (api, input, ct) => await api.GetAsync<BookDto>($"books/{input.Id}", ct),
        },
        new("book", "cover", "Coverbild eines Buchs holen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetCover"],
            Parameters = [Id],
            ExecuteAsync = async (api, input, ct) => await api.GetImageAsync($"books/{input.Id}/cover", ct),
        },
        new("book", "update", "Angaben eines Buchs ändern; nicht genannte bleiben, leere werden gelöscht")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["UpdateBook"],
            Parameters =
            [
                Id,
                Title,
                .. Details.Select(p => p == Authors ? p with { Summary = "Autor, mehrfach möglich; ersetzt alle bisherigen" } : p),
            ],
            ExecuteAsync = async (api, input, ct) =>
            {
                // The API replaces the whole book. Patching the raw JSON also keeps fields
                // that a newer server knows and this version does not.
                var book = await api.GetAsync<JsonObject>($"books/{input.Id}", ct);
                return await api.PutAsync<BookDto>($"books/{input.Id}", input.ApplyTo(book), ct);
            },
        },
        new("book", "rate", "Buch mit 1 bis 5 Sternen bewerten; leer nimmt die Bewertung zurück")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["RateBook"],
            Parameters =
            [
                Id,
                new("rating", "1 (gar nicht) bis 5 (großartig)", VerbValueKind.Integer)
                {
                    Required = true, Positional = true, Clearable = true,
                },
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<BookDto>($"books/{input.Id}/rating", input.ToBody(), ct),
        },
        new("book", "delete", "Buch löschen")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["DeleteBook"],
            Parameters = [Id],
            DescribeTargetAsync = async (api, input, ct) =>
                $"„{(await api.GetAsync<BookDto>($"books/{input.Id}", ct)).Title}“",
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "books", input.Id, ct),
        },
        new("author", "add", "Autor anlegen")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["AddAuthor"],
            Parameters = [new("name", "Name") { Required = true, Positional = true }],
            ExecuteAsync = async (api, input, ct) => await api.PostAsync<AuthorDto>("authors", input.ToBody(), ct),
        },
        new("author", "list", "Autoren suchen, mit Anzahl ihrer Bücher")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListAuthors"],
            Parameters = [new("search", "Suchtext für den Namen"), Skip, Take],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<AuthorDto>>("authors" + input.ToQueryString(), ct),
        },
        new("author", "get", "Einen Autor anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetAuthor"],
            Parameters = [Id],
            ExecuteAsync = async (api, input, ct) => await api.GetAsync<AuthorDto>($"authors/{input.Id}", ct),
        },
        new("author", "update", "Autor umbenennen, gilt für alle seine Bücher")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["UpdateAuthor"],
            Parameters = [Id, new("name", "Neuer Name") { Required = true }],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<AuthorDto>($"authors/{input.Id}", input.ToBody(), ct),
        },
        new("author", "delete", "Autor löschen; seine Bücher bleiben, verlieren aber diesen Autor")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["DeleteAuthor"],
            Parameters = [Id],
            DescribeTargetAsync = async (api, input, ct) =>
            {
                var author = await api.GetAsync<AuthorDto>($"authors/{input.Id}", ct);
                return $"„{author.Name}“ (Bücher: {author.BookCount})";
            },
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "authors", input.Id, ct),
        },
        new("library", "stats", "Kennzahlen der Bibliothek")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetStats"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<LibraryStatsDto>("stats", ct),
        },
        new("library", "taste", "Beliebte Genres und Autoren laut den eigenen Bewertungen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetTaste"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<TasteDto>("taste", ct),
        },
        new("library", "export", "Gesamte Bibliothek als JSON ausgeben")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ExportLibrary"],
            // Raw, so that a backup never loses fields this version does not know.
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<JsonObject>("export", ct),
        },
        new("library", "import", "Exportierte Bibliothek einspielen; vorhandene Bücher bleiben unverändert")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["ImportLibrary"],
            Parameters =
            [
                new("library", "Inhalt eines Exports", VerbValueKind.Json) { OptionName = "datei", Required = true, Positional = true },
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PostAsync<ImportResult>("import", input["library"]!, ct),
        },
        .. CommunityVerbs,
        .. ModerationVerbs,
    ];

    private static async Task<object> DeleteAsync(BooklyApi api, string collection, int id, CancellationToken ct)
    {
        await api.DeleteAsync($"{collection}/{id}", ct);
        return new DeletedEntry(id);
    }

    private static VerbParameter Choice<TEnum>(string name, string summary) where TEnum : struct, Enum =>
        new(name, summary, VerbValueKind.Choice) { Choices = Enum.GetNames<TEnum>() };
}
