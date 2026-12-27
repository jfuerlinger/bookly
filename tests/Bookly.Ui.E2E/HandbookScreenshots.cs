using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

/// <summary>
/// Takes the screenshots of the user documentation in docs/benutzerhandbuch/bilder.
/// Runs only when selected by name and only against an empty library, so that no private books end up in the pictures.
/// </summary>
[TestFixture, Explicit("Erzeugt die Bilder des Benutzerhandbuchs"), NonParallelizable]
public class HandbookScreenshots : BooklyPageTest
{
    private const string KnownIsbn = "9783150099001";
    private const string NewIsbn = "9783150091906";
    private const string UnknownIsbn = "9783150001257";

    private static readonly ViewportSize Phone = new() { Width = 390, Height = 844 };
    private static readonly ViewportSize Desktop = DesktopWithHeight(800);

    private static readonly HttpClient Api = new() { BaseAddress = new Uri(ApiBaseUrl) };

    private bool _imported;

    [OneTimeSetUp]
    public async Task ImportSampleBooksAsync()
    {
        Assert.That(await GetBooksAsync(), Is.Empty, "Die Bilder brauchen eine leere Bibliothek.");

        _imported = true;
        var response = await Api.PostAsJsonAsync("/api/library/import", new { version = 1, books = SampleBooks() });
        response.EnsureSuccessStatusCode();
    }

    [OneTimeTearDown]
    public async Task DeleteSampleBooksAsync()
    {
        // The library was empty before, so everything in it now comes from this run
        if (!_imported)
            return;
        foreach (var book in await GetBooksAsync())
            await DeleteAsync(book);
    }

    [Test]
    public async Task Library()
    {
        var desktop = await OpenAsync(Desktop);
        await ShowAsync(desktop, "/", "Unsere Bibliothek");
        await SaveAsync(desktop, "bibliothek");

        var phone = await OpenAsync(Phone);
        await ShowAsync(phone, "/", "Unsere Bibliothek");
        await SaveAsync(phone, "bibliothek-handy");

        var dark = await OpenAsync(Phone, ColorScheme.Dark);
        await ShowAsync(dark, "/", "Unsere Bibliothek");
        await SaveAsync(dark, "bibliothek-dunkel");
    }

    [Test]
    public async Task Search()
    {
        var page = await OpenAsync(DesktopWithHeight(620));
        await ShowAsync(page, "/?q=kafka", "Unsere Bibliothek");
        await Expect(page.GetByText("2 Bücher")).ToBeVisibleAsync();
        await SaveAsync(page, "suche");

        await ShowAsync(page, "/?filter=Lent", "Unsere Bibliothek");
        await Expect(page.GetByText("2 Bücher")).ToBeVisibleAsync();
        await SaveAsync(page, "filter-verliehen");
    }

    [Test]
    public async Task Book()
    {
        var page = await OpenAsync(DesktopWithHeight(1000));
        await ShowAsync(page, "/?q=schachnovelle", "Unsere Bibliothek");
        await page.GetByRole(AriaRole.Link, new() { Name = "Schachnovelle" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Schachnovelle" })).ToBeVisibleAsync();
        await SaveAsync(page, "buch");

        await page.GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
        var confirm = page.Locator(".detail-main > .actions");
        await Expect(confirm).ToContainTextAsync("Wirklich löschen?");
        await SaveAsync(confirm, "buch-loeschen");

        await ShowAsync(page, "/?q=krambambuli", "Unsere Bibliothek");
        await page.GetByRole(AriaRole.Link, new() { Name = "Krambambuli" }).ClickAsync();
        var lending = page.Locator("section.card").Filter(new() { HasText = "Verleih" });
        await Expect(lending).ToContainTextAsync("Verliehen an Anna");
        await SaveAsync(lending, "verleih");
    }

    [Test]
    public async Task ManualEntry()
    {
        var page = await OpenAsync(DesktopWithHeight(640));
        await ShowAsync(page, "/add", "Neues Buch");
        await page.GetByLabel("Titel", new() { Exact = true }).FillAsync("Rezepte aus dem Mühlviertel");
        await page.GetByLabel("Autoren").FillAsync("Maria Muster; Franz Muster");
        await page.GetByLabel("Seiten").FillAsync("96");
        await SaveAsync(page, "buch-anlegen");
    }

    [Test]
    public async Task Stats()
    {
        var page = await OpenAsync(Desktop);
        await ShowAsync(page, "/stats", "Statistik");
        await Expect(page.GetByText("Häufigste Autoren")).ToBeVisibleAsync();
        await SaveAsync(page, "statistik", fullPage: true);
        await SaveAsync(page.Locator("section.card").Filter(new() { HasText = "Sichern und übertragen" }), "sichern");
    }

    [Test]
    public async Task CommandLine()
    {
        await SaveTerminalAsync("kommandozeile", ["book", "list", "--search", "zweig"], ["library", "stats"]);
        await SaveTerminalAsync("kommandozeile-hilfe", ["book", "list", "--help"]);
    }

    /// <summary>Needs the internet for the book catalogs.</summary>
    [Test]
    public async Task Scan()
    {
        var phone = await OpenAsync(Phone);
        await ShowBarcodeToCameraAsync(phone, KnownIsbn);
        await ShowAsync(phone, "/scan", "Bücher scannen");
        await phone.GetByRole(AriaRole.Button, new() { Name = "Kamera starten" }).ClickAsync();
        await Expect(phone.GetByText("ISBN erkannt")).ToBeVisibleAsync(new() { Timeout = 15000 });
        await SaveAsync(phone, "scannen-kamera");

        var page = await OpenAsync(Desktop);
        await ShowAsync(page, "/scan", "Bücher scannen");
        foreach (var (isbn, outcome) in new[]
                 {
                     (UnknownIsbn, "Von Hand eintragen"),
                     (KnownIsbn, "War schon da"),
                     (NewIsbn, "Aufgenommen"),
                 })
        {
            await page.GetByLabel("oder ISBN eintippen").FillAsync(isbn);
            await page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();
            await Expect(page.Locator(".scan-item").First).ToContainTextAsync(outcome, new() { Timeout = 30000 });
        }
        await SaveAsync(page.GetByRole(AriaRole.Region, new() { Name = "Gescannte Bücher" }), "scannen-ergebnis");

        // The other pictures show the sample books only
        var added = (await GetBooksAsync()).Single(b => b.GetProperty("normalizedIsbn").GetString() == NewIsbn);
        await DeleteAsync(added);
    }

    private static ViewportSize DesktopWithHeight(int height) => new() { Width = 1280, Height = height };

    private async Task<IPage> OpenAsync(ViewportSize viewport, ColorScheme colorScheme = ColorScheme.Light)
    {
        var context = await Browser.NewContextAsync(new()
        {
            ViewportSize = viewport,
            DeviceScaleFactor = 2,
            ColorScheme = colorScheme,
            ReducedMotion = ReducedMotion.Reduce,
            Locale = "de-AT",
        });
        await context.RouteAsync("**/covers/**", ShowSampleCoverAsync);
        return await context.NewPageAsync();
    }

    /// <summary>Covers of publishers are protected by copyright, so the sample books have covers of our own in SampleCovers.</summary>
    private static async Task ShowSampleCoverAsync(IRoute route)
    {
        var id = new Uri(route.Request.Url).Segments[^1];
        var book = await Api.GetFromJsonAsync<JsonElement>($"/api/library/books/{id}");
        var name = book.GetProperty("title").GetString()!.ToLowerInvariant().Replace("- ", "-").Replace(' ', '-');
        await route.FulfillAsync(new()
        {
            ContentType = "image/svg+xml",
            Body = await File.ReadAllTextAsync(SourcePath($"SampleCovers/{name}.svg")),
        });
    }

    private async Task ShowAsync(IPage page, string path, string heading)
    {
        await page.GotoAsync(UiBaseUrl + path, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading })).ToBeVisibleAsync();
    }

    /// <summary>Runs the CLI and shows the real output in a drawn terminal window.</summary>
    private async Task SaveTerminalAsync(string name, params string[][] commands)
    {
        var text = new StringBuilder();
        foreach (var command in commands)
        {
            var (exitCode, output, error) = await BooklyCli.RunAsync(UiBaseUrl, command);
            Assert.That(exitCode, Is.Zero, error);
            text.Append("> bookly ").AppendJoin(' ', command).Append('\n').Append(output.TrimEnd()).Append("\n\n");
        }

        var page = await OpenAsync(Desktop);
        await page.SetContentAsync($"""
            <pre style="display:inline-block;margin:0;padding:20px 24px;border-radius:10px;background:#1e1e2e;color:#e6e6f0;font:14px/1.5 'DejaVu Sans Mono',Menlo,Consolas,monospace">{WebUtility.HtmlEncode(text.ToString().TrimEnd())}</pre>
            """);
        await SaveAsync(page.Locator("pre"), name);
    }

    private static async Task SaveAsync(IPage page, string name, bool fullPage = false)
    {
        await WaitForCoversAsync(page);
        await page.ScreenshotAsync(new() { Path = PicturePath(name), FullPage = fullPage, Animations = ScreenshotAnimations.Disabled });
    }

    private static async Task SaveAsync(ILocator element, string name)
    {
        await WaitForCoversAsync(element.Page);
        await element.ScreenshotAsync(new() { Path = PicturePath(name), Animations = ScreenshotAnimations.Disabled });
    }

    /// <summary>Covers further down are loaded only when scrolled into view and are not in the picture.</summary>
    private static Task WaitForCoversAsync(IPage page) => page.WaitForFunctionAsync(
        "() => [...document.images].every(i => i.loading === 'lazy' || (i.complete && i.naturalWidth > 0))");

    private static string PicturePath(string name) => SourcePath($"../../docs/benutzerhandbuch/bilder/{name}.png");

    private static string SourcePath(string path, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, path);

    private static async Task<List<JsonElement>> GetBooksAsync()
    {
        var page = await Api.GetFromJsonAsync<JsonElement>("/api/library/books?take=100");
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    private static async Task DeleteAsync(JsonElement book) =>
        (await Api.DeleteAsync($"/api/library/books/{book.GetProperty("id").GetInt32()}")).EnsureSuccessStatusCode();

    /// <summary>Classics and invented people only. Dates are relative, so the statistics always look alive.</summary>
    private static object[] SampleBooks()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var number = 0;

        return
        [
            Book("Rezepte von Oma", "Maria Muster", "Finished", 64, rating: 5, finishedDaysAgo: 200),
            Book("Der Prozess", "Franz Kafka", "Unread", 271),
            Book("Die Verwandlung", "Franz Kafka", "Finished", 80, rating: 4, finishedDaysAgo: 150, isbn: KnownIsbn),
            Book("Effi Briest", "Theodor Fontane", "Wishlist", 354),
            Book("Bergkristall", "Adalbert Stifter", "Finished", 77, rating: 4, finishedDaysAgo: 120),
            Book("Heidis Lehr- und Wanderjahre", "Johanna Spyri", "Finished", 240, rating: 5, finishedDaysAgo: 90),
            Book("Der Schimmelreiter", "Theodor Storm", "Unread", 158, lentTo: "Karl"),
            Book("Alice im Wunderland", "Lewis Carroll", "Finished", 138, rating: 5, finishedDaysAgo: 88),
            Book("Radetzkymarsch", "Joseph Roth", "Wishlist", 416),
            Book("Traumnovelle", "Arthur Schnitzler", "Finished", 112, rating: 3, finishedDaysAgo: 45),
            Book("Krambambuli", "Marie von Ebner-Eschenbach", "Finished", 48, rating: 4, finishedDaysAgo: 40, lentTo: "Anna"),
            Book("Die Welt von Gestern", "Stefan Zweig", "Reading", 512),
            Book("Schachnovelle", "Stefan Zweig", "Finished", 110, rating: 5, finishedDaysAgo: 10,
                notes: "In einem Rutsch gelesen. Vorher „Die Welt von Gestern“ anfangen!",
                description: "Auf einem Passagierdampfer von New York nach Buenos Aires tritt ein geheimnisvoller Fremder gegen den Schachweltmeister an."),
        ];

        object Book(string title, string author, string status, int pages, int? rating = null, int? finishedDaysAgo = null,
            string? isbn = null, string? lentTo = null, string? notes = null, string? description = null)
        {
            DateOnly? finished = finishedDaysAgo is { } days ? today.AddDays(-days) : null;
            return new
            {
                title,
                authors = new[] { author },
                status,
                pageCount = pages,
                rating,
                normalizedIsbn = isbn,
                notes,
                description,
                lentTo,
                lentOn = lentTo is null ? (DateOnly?)null : today.AddDays(-21),
                startedOn = status == "Reading" ? today.AddDays(-5) : finished?.AddDays(-7),
                finishedOn = finished,
                language = "de",
                metadataSource = "manual",
                // Only its presence matters: the picture itself comes from SampleCovers
                coverLargeUrl = "https://books.google.com/handbook",
                createdAtUtc = DateTime.UtcNow.Date.AddDays(-30).AddMinutes(number++),
            };
        }
    }
}
