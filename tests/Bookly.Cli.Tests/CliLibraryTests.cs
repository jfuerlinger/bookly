using System.Text.Json;
using Bookly.Api.Integration.Tests.Infrastructure;

namespace Bookly.Cli.Tests;

public sealed class CliLibraryTests(PostgresContainer postgres) : ApiTestBase(postgres), IDisposable
{
    private readonly string _connectionString = postgres.ConnectionString;
    private CliRunner? _runner;

    private CliRunner Cli => _runner ??= new CliRunner(() => Factory.Server.CreateHandler())
    {
        Variables = { ["BOOKLY_SERVER"] = "http://localhost" },
    };

    public void Dispose() => _runner?.Dispose();

    private async Task<JsonElement> JsonAsync(params string[] args)
    {
        var run = await Cli.RunAsync([.. args, "--output", "json"]);
        Assert.True(run.ExitCode == 0, run.Error);
        return JsonDocument.Parse(run.Out).RootElement;
    }

    private async Task<string> AddAsync(params string[] args) =>
        (await JsonAsync(["book", "add-manual", .. args])).GetProperty("id").ToString();

    [Fact]
    public async Task AddByIsbn_TellsWhenTheBookIsAlreadyThere()
    {
        var first = await JsonAsync("book", "add-by-isbn", "978-0-306-40615-7", "--status", "finished", "--author", "A", "--author", "B");
        Assert.False(first.GetProperty("alreadyExisted").GetBoolean());
        Assert.Equal("Finished", first.GetProperty("book").GetProperty("status").GetString());
        Assert.Equal(2, first.GetProperty("book").GetProperty("authors").GetArrayLength());

        var second = await Cli.RunAsync("book", "add-by-isbn", "9780306406157");
        Assert.Equal(0, second.ExitCode);
        Assert.StartsWith("Schon in der Bibliothek", second.Out);
    }

    [Fact]
    public async Task AddFromAmazon_TakesTheSharedLink()
    {
        var first = await JsonAsync("book", "add-from-amazon", "https://www.amazon.de/dp/0306406152?ref_=x", "--status", "Wishlist");
        Assert.Equal("Wishlist", first.GetProperty("book").GetProperty("status").GetString());

        var second = await Cli.RunAsync("book", "add-from-amazon", "https://www.amazon.de/dp/0306406152");
        Assert.StartsWith("Schon in der Bibliothek", second.Out);

        var wrong = await Cli.RunAsync("book", "add-from-amazon", "https://example.com");
        Assert.Equal(1, wrong.ExitCode);
        Assert.Contains("kein Link zu einem Buch bei Amazon", wrong.Error);
    }

    [Fact]
    public async Task Update_ChangesOnlyWhatIsStated_AndEmptyDeletes()
    {
        var id = await AddAsync("Momo", "--author", "Michael Ende", "--page-count", "304", "--notes", "Geschenk", "--lent-to", "Anna");

        var book = await JsonAsync("book", "update", id, "--rating=5", "--lent-to", "", "--published-on", "1973-01-01");

        Assert.Equal("Momo", book.GetProperty("title").GetString());
        Assert.Equal("Michael Ende", book.GetProperty("authors")[0].GetString());
        Assert.Equal(304, book.GetProperty("pageCount").GetInt32());
        Assert.Equal("Geschenk", book.GetProperty("notes").GetString());
        Assert.Equal(5, book.GetProperty("rating").GetInt32());
        Assert.Equal("1973-01-01", book.GetProperty("publishedOn").GetString());
        Assert.Equal(JsonValueKind.Null, book.GetProperty("lentTo").ValueKind);
    }

    [Fact]
    public async Task Rating_ShapesTasteAndRecommendations()
    {
        var id = await AddAsync("Momo", "--author", "Michael Ende", "--genre", "fantasy", "--genre", "Children", "--status", "Finished");
        Assert.Equal(1, (await JsonAsync("book", "list", "--unrated")).GetProperty("totalCount").GetInt32());
        Assert.StartsWith("Noch nichts bewertet", (await Cli.RunAsync("library", "taste")).Out);

        Assert.Equal(5, (await JsonAsync("book", "rate", id, "5")).GetProperty("rating").GetInt32());

        Assert.Matches("Genres +Fantasy; Kinderbücher", (await Cli.RunAsync("book", "get", id)).Out);
        Assert.Matches("Michael Ende +1 +5", (await Cli.RunAsync("library", "taste")).Out);
        await Cli.RunAsync("profile", "set-location", "--latitude", "48.2", "--longitude", "14.1");
        Assert.StartsWith("Noch keine Empfehlungen", (await Cli.RunAsync("shared", "recommend")).Out);
        Assert.Equal(1, (await Cli.RunAsync("book", "update", id, "--genre", "Quatsch")).ExitCode);
        Assert.Equal(JsonValueKind.Null, (await JsonAsync("book", "rate", id, "")).GetProperty("rating").ValueKind);
    }

    [Fact]
    public async Task People_CanBeFound_Befriended_Written_AndBlocked()
    {
        using var other = new CliRunner(() => Factory.Server.CreateHandler())
        {
            Variables = { ["BOOKLY_SERVER"] = "http://localhost", ["BOOKLY_API_KEY"] = "unused", ["BOOKLY_USER"] = "anna@example.com" },
        };
        await other.RunAsync("profile", "update", "--name", "Anna");
        await other.RunAsync("profile", "set-location", "--latitude", "48.306", "--longitude", "14.286");
        await other.RunAsync("book", "add-manual", "Momo");
        Assert.Equal("Geänderte Bücher: 1", (await other.RunAsync("library", "set-visibility", "--published")).Out);

        await JsonAsync("profile", "update", "--name", "Bert");
        Assert.False((await JsonAsync("profile", "set-welcome-tour", "--show=false")).GetProperty("showWelcomeTour").GetBoolean());
        var location = (await JsonAsync("profile", "set-location", "--latitude", "48.234", "--longitude=14.106")).GetProperty("location");
        Assert.Equal(48.23, location.GetProperty("latitude").GetDouble());
        var book = Assert.Single((await JsonAsync("shared", "nearby", "--radius-km", "20")).GetProperty("items").EnumerateArray());
        Assert.Matches("Von +Anna", (await Cli.RunAsync("shared", "get", book.GetProperty("id").ToString())).Out);
        var anna = book.GetProperty("ownerId").ToString();

        Assert.Contains("angefragt", (await Cli.RunAsync("friend", "add", anna)).Out);
        Assert.Contains("angefragt", (await Cli.RunAsync("friend", "list")).Out);
        await Cli.RunAsync("chat", "send", anna, "Borgst du mir \u001b[31mMomo?");
        Assert.DoesNotContain('\u001b', (await other.RunAsync("chat", "list")).Out);
        Assert.Contains("Momo?", (await other.RunAsync("chat", "list")).Out);

        Assert.Contains("gesperrt", (await Cli.RunAsync("block", "add", anna)).Out);
        Assert.NotEqual(0, (await Cli.RunAsync("person", "get", anna)).ExitCode);
        Assert.Equal(0, (await Cli.RunAsync("block", "remove", anna, "--force")).ExitCode);
        Assert.Equal("Deine Sperrliste ist leer.", (await Cli.RunAsync("block", "list")).Out);
    }

    [Fact]
    public async Task List_FiltersAndFormats()
    {
        await AddAsync("Momo, die Schildkröte", "--author", "Michael Ende", "--status", "Finished");
        await AddAsync("=1+1", "--lent-to", "Anna & Bert");

        var table = await Cli.RunAsync("book", "list", "--search", "ENDE");
        Assert.Contains("Momo, die Schildkröte", table.Out);
        Assert.EndsWith("Gesamt: 1", table.Out);
        Assert.Contains("1 von 2", (await Cli.RunAsync("book", "list", "--take", "1", "--sort", "title")).Out);
        Assert.Equal("Keine Bücher gefunden.", (await Cli.RunAsync("book", "list", "--status", "Wishlist")).Out);

        var csv = (await Cli.RunAsync("book", "list", "--output", "csv")).Out;
        Assert.Contains("\"Momo, die Schildkröte\"", csv);
        Assert.Contains(",'=1+1,", csv);

        Assert.Equal("=1+1", (await JsonAsync("book", "list", "--lent")).GetProperty("items")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task Delete_AsksFirst()
    {
        var id = await AddAsync("Momo");

        var no = await Cli.RunWithInputAsync("n\n", "book", "delete", id);
        Assert.Equal(1, no.ExitCode);
        Assert.Contains("„Momo“", no.Error);
        Assert.Equal(1, (await Cli.RunAsync("book", "delete", id)).ExitCode);
        Assert.Equal(0, (await Cli.RunAsync("book", "get", id)).ExitCode);

        Assert.Equal(0, (await Cli.RunWithInputAsync("j\n", "book", "delete", id)).ExitCode);
        var gone = await Cli.RunAsync("book", "delete", id, "--force");
        Assert.Equal((1, "Diesen Eintrag gibt es nicht."), (gone.ExitCode, gone.Error));
    }

    [Fact]
    public async Task Authors_AddListRenameDelete()
    {
        await AddAsync("Momo", "--author", "Ende, Michael");
        var id = (await JsonAsync("author", "list", "--search", "ende")).GetProperty("items")[0].GetProperty("id").ToString();

        Assert.Equal("Michael Ende", (await JsonAsync("author", "update", id, "--name", "Michael Ende")).GetProperty("name").GetString());
        Assert.Contains("Michael Ende", (await Cli.RunAsync("book", "list")).Out);
        Assert.Contains("Bücher  1", (await Cli.RunAsync("author", "get", id)).Out);

        Assert.Equal(0, (await Cli.RunAsync("author", "add", "Astrid Lindgren")).ExitCode);
        Assert.Contains("bereits", (await Cli.RunAsync("author", "add", "Astrid Lindgren")).Error);

        Assert.Contains("Bücher: 1", (await Cli.RunWithInputAsync("j", "author", "delete", id)).Error);
        Assert.Contains("Momo", (await Cli.RunAsync("book", "list")).Out);
    }

    [Fact]
    public async Task ExportImportStatsAndCover()
    {
        var id = await AddAsync("Momo", "--status", "Finished", "--rating", "5");
        var backup = Path.Combine(Cli.Directory, "backup.json");

        Assert.Equal("", (await Cli.RunAsync("library", "export", "--file", backup)).Out);
        await Cli.RunAsync("book", "delete", id, "--force");
        var imported = await Cli.RunAsync("library", "import", backup);
        Assert.True(imported.ExitCode == 0, imported.Error);
        Assert.Contains("Importiert    1", imported.Out);
        Assert.Contains("Importiert    0", (await Cli.RunWithInputAsync(File.ReadAllText(backup), "library", "import", "-")).Out);

        Assert.Contains("Gelesen               1", (await Cli.RunAsync("library", "stats")).Out);

        Assert.Equal(1, (await Cli.RunAsync("book", "cover", "0", "--file", "x.jpg")).ExitCode);
    }

    [Fact]
    public async Task Cover_IsSavedAsFile()
    {
        const string url = "https://covers.example.com/1.jpg";
        var export = $$"""{"version":1,"books":[{"title":"Momo","metadataSource":"test","coverLargeUrl":"{{url}}"}]}""";
        var imported = await Cli.RunWithInputAsync(export, "library", "import", "-");
        Assert.True(imported.ExitCode == 0, imported.Error);
        var id = (await JsonAsync("book", "list")).GetProperty("items")[0].GetProperty("id").ToString();
        var file = Path.Combine(Cli.Directory, "cover.jpg");

        Assert.Contains("--file", (await Cli.RunAsync("book", "cover", id)).Error);
        var saved = await Cli.RunAsync("book", "cover", id, "--file", file);

        Assert.True(saved.ExitCode == 0, saved.Error);
        Assert.Equal(StubCoverDownloader.Image, await File.ReadAllBytesAsync(file, Ct));
    }

    [Theory]
    [InlineData("Unbekannter Befehl", "book", "fly")]
    [InlineData("Unbekannter Befehl", "book")]
    [InlineData("Unbekannte Option: --titel", "book", "list", "--titel", "x")]
    [InlineData("Unbekannte Option: --force", "book", "list", "--force")]
    [InlineData("Unerwartete Angabe: Ende", "book", "add-manual", "Michael", "Ende")]
    [InlineData("<id> fehlt", "book", "get")]
    [InlineData("<id> muss eine ganze Zahl sein", "book", "get", "abc")]
    [InlineData("--status muss einer", "book", "list", "--status", "1")]
    [InlineData("--started-on muss ein Datum", "book", "update", "1", "--started-on", "1.2.2026")]
    [InlineData("--rating darf nur einmal", "book", "update", "1", "--rating", "1", "--rating", "2")]
    [InlineData("--name fehlt", "author", "update", "1")]
    [InlineData("fehlt der Wert", "book", "list", "--search")]
    [InlineData("rating: Die Bewertung", "book", "add-manual", "X", "--rating", "9")]
    [InlineData("isbn:", "book", "add-by-isbn", "123")]
    public async Task WrongInput_IsExplained(string message, params string[] args)
    {
        var run = await Cli.RunAsync(args);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(message, run.Error);
        Assert.Empty(run.Out);
    }

    [Fact]
    public async Task ApiKey_IsSent()
    {
        var key = new string('k', 32);
        await using var secured = new BooklyApiFactory(_connectionString, key);
        using var cli = new CliRunner(() => secured.Server.CreateHandler());
        cli.Variables["BOOKLY_SERVER"] = "http://localhost";

        Assert.Equal(3, (await cli.RunAsync("library", "stats")).ExitCode);
        cli.Variables["BOOKLY_API_KEY"] = key;
        Assert.Contains("Benutzer fehlt", (await cli.RunAsync("library", "stats")).Error);
        cli.Variables["BOOKLY_USER"] = "reader@example.com";
        Assert.Equal(0, (await cli.RunAsync("library", "stats")).ExitCode);
    }
}
