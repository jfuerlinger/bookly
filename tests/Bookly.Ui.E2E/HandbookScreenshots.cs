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
        await ShowAsync(desktop, "/", "Meine Bibliothek");
        await SaveAsync(desktop, "bibliothek");

        var phone = await OpenAsync(Phone);
        await ShowAsync(phone, "/", "Meine Bibliothek");
        await SaveAsync(phone, "bibliothek-handy");

        var dark = await OpenAsync(Phone, ColorScheme.Dark);
        await ShowAsync(dark, "/", "Meine Bibliothek");
        await SaveAsync(dark, "bibliothek-dunkel");
    }

    [Test]
    public async Task LostConnection()
    {
        var page = await OpenAsync(Phone);
        var connection = await ControlConnectionAsync(page);
        await ShowAsync(page, "/", "Meine Bibliothek");
        await connection.BreakAsync();
        await Expect(page.Locator("html")).ToHaveClassAsync("is-reconnecting");
        // Hold the running light where it is easy to see
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        await page.AddStyleTagAsync(new() { Content = ".app-nav::after { animation-play-state: paused !important; animation-delay: -0.8s !important; }" });
        await page.Locator(".app-nav").ScreenshotAsync(new() { Path = PicturePath("verbindung") });
    }

    [Test]
    public async Task Search()
    {
        var page = await OpenAsync(DesktopWithHeight(620));
        await ShowAsync(page, "/?q=kafka", "Meine Bibliothek");
        await Expect(page.GetByText("2 Bücher")).ToBeVisibleAsync();
        await SaveAsync(page, "suche");

        await ShowAsync(page, "/?filter=Lent", "Meine Bibliothek");
        await Expect(page.GetByText("2 Bücher")).ToBeVisibleAsync();
        await SaveAsync(page, "filter-verliehen");

        var phone = await OpenAsync(Phone);
        await ShowBarcodeToCameraAsync(phone, KnownIsbn);
        // The reader never finishes loading, because the camera closes with the first code
        await phone.RouteAsync("**/*.wasm", _ => Task.CompletedTask);
        await ShowAsync(phone, "/", "Meine Bibliothek");
        await phone.GetByRole(AriaRole.Button, new() { Name = "Strichcode scannen und suchen" }).ClickAsync();
        await Expect(phone.GetByLabel("Kamerabild")).ToBeVisibleAsync();
        await Expect(phone.GetByRole(AriaRole.Button, new() { Name = "Kamera beenden" })).ToBeEnabledAsync();
        await SaveAsync(phone, "suche-strichcode");
    }

    [Test]
    public async Task Book()
    {
        var page = await OpenAsync(DesktopWithHeight(1000));
        await ShowAsync(page, "/?q=schachnovelle", "Meine Bibliothek");
        await page.GetByRole(AriaRole.Link, new() { Name = "Schachnovelle" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Schachnovelle" })).ToBeVisibleAsync();
        await SaveAsync(page, "buch");

        await page.GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
        var confirm = page.Locator(".detail-main > .actions");
        await Expect(confirm).ToContainTextAsync("Wirklich löschen?");
        await SaveAsync(confirm, "buch-loeschen");

        await ShowAsync(page, "/?q=krambambuli", "Meine Bibliothek");
        await page.GetByRole(AriaRole.Link, new() { Name = "Krambambuli" }).ClickAsync();
        var lending = page.Locator(".panel > section").Filter(new() { HasText = "Verleih" });
        await Expect(lending).ToContainTextAsync("Verliehen an Anna");
        await SaveAsync(lending, "verleih");
    }

    [Test]
    public async Task OtherPeople()
    {
        var people = new Dictionary<string, HttpClient>();
        foreach (var (name, latitude, longitude, titles) in new[]
                 {
                     ("Anna", 48.21, 14.13, new[] { "Traumnovelle", "Bergkristall" }),
                     ("Karl", 48.25, 14.03, ["Der Prozess", "Die Verwandlung", "Krambambuli"]),
                     ("Lisbeth", 48.31, 14.29, ["Alice im Wunderland", "Heidis Lehr- und Wanderjahre"]),
                 })
        {
            var person = people[name] = CreateClientFor($"handbook-{name}@example.com");
            await SetProfileAsync(person, name, latitude, longitude);
            var books = SampleBooks().Where(b => titles.Contains(JsonSerializer.SerializeToElement(b).GetProperty("title").GetString()));
            await SendAsync(person, HttpMethod.Post, "import", new { version = 1, books });
            await SendAsync(person, HttpMethod.Put, "books/visibility", new { isPublished = true });
        }
        await SetProfileAsync(Api, "Maria", 48.19, 14.11);
        var me = await IdAsync(Api);

        var phone = await OpenAsync(Phone);
        await ShowAsync(phone, "/entdecken", "Bücher in der Nähe");
        var page = await OpenAsync(Desktop);
        await ShowAsync(page, "/entdecken", "Bücher in der Nähe");
        await Expect(page.GetByText("7 Bücher rund um")).ToBeVisibleAsync();
        await SaveAsync(page, "entdecken");
        await SaveRecommendationsAsync(people["Karl"]);

        await page.GetByRole(AriaRole.Link, new() { Name = "Bergkristall" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nachfragen" })).ToBeVisibleAsync();
        await SaveAsync(page, "angebot");

        var anna = await IdAsync(people["Anna"]);
        await SendAsync(Api, HttpMethod.Post, $"chats/{anna}", new { text = "Hallo Anna, würdest du mir „Bergkristall“ borgen?" });
        await SendAsync(people["Anna"], HttpMethod.Put, $"chats/{me}/read");
        await SendAsync(people["Anna"], HttpMethod.Post, $"chats/{me}", new { text = "Gern! Magst du es am Samstag abholen?" });
        await SendAsync(Api, HttpMethod.Post, $"chats/{anna}", new { text = "Passt, ich komme am Vormittag vorbei." });
        await ShowAsync(phone, $"/nachrichten/{anna}", "Anna");
        await Expect(phone.GetByText("am Vormittag")).ToBeVisibleAsync();
        await Expect(phone.Locator(".app-nav .counter")).ToHaveCountAsync(0);
        await SaveAsync(phone, "chat");

        var karl = await IdAsync(people["Karl"]);
        await SendAsync(people["Karl"], HttpMethod.Post, $"chats/{me}", new { text = "Verkaufe Briefmarken, nur heute zum halben Preis!" });
        await SendAsync(people["Karl"], HttpMethod.Post, $"chats/{me}", new { text = "Letzte Chance, schreib mir sofort!" });
        page = await OpenAsync(DesktopWithHeight(1000));
        await ShowAsync(page, $"/person/{karl}", "Karl");
        await page.GetByRole(AriaRole.Button, new() { Name = "Melden" }).ClickAsync();
        await page.GetByLabel("Grund").SelectOptionAsync("Spam");
        await page.GetByLabel("Was ist passiert?").FillAsync("Karl schickt mir nur Werbung.");
        await SaveAsync(page.Locator("form.card"), "melden");
        await page.GetByRole(AriaRole.Button, new() { Name = "Meldung abschicken" }).ClickAsync();
        await Expect(page.GetByText("Danke, die Meldung")).ToBeVisibleAsync();
        page = await OpenAsync(DesktopWithHeight(760));
        await ShowAsync(page, "/meldungen", "Meldungen");
        await Expect(page.GetByText("Letzte Chance")).ToBeVisibleAsync();
        await SaveAsync(page, "meldungen");
        await page.GetByRole(AriaRole.Button, new() { Name = "Erledigt" }).ClickAsync();
        await Expect(page.GetByText("Keine offenen Meldungen.")).ToBeVisibleAsync();
        await SendAsync(Api, HttpMethod.Put, $"chats/{karl}/read");

        await SendAsync(Api, HttpMethod.Put, $"friends/{anna}");
        await SendAsync(people["Anna"], HttpMethod.Put, $"friends/{me}");
        await SendAsync(people["Karl"], HttpMethod.Put, $"friends/{me}");
        page = await OpenAsync(DesktopWithHeight(660));
        await ShowAsync(page, "/freunde", "Freunde");
        await Expect(page.GetByText("Deine Freunde")).ToBeVisibleAsync();
        await SaveAsync(page, "freunde");

        await SendAsync(Api, HttpMethod.Put, $"blocks/{await IdAsync(people["Lisbeth"])}");
        page = await OpenAsync(DesktopWithHeight(1000));
        await ShowAsync(page, "/profil", "Profil");
        await SaveAsync(page, "profil");
        await SaveAsync(page.Locator("#sperrliste"), "sperrliste");

        await ShowAsync(page, "/?q=schachnovelle", "Meine Bibliothek");
        await page.GetByRole(AriaRole.Link, new() { Name = "Schachnovelle" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Veröffentlichen" }).ClickAsync();
        var visibility = page.Locator(".panel > section").Filter(new() { HasText = "Sichtbarkeit" });
        await Expect(visibility).ToContainTextAsync("Auf privat setzen");
        await SaveAsync(visibility, "sichtbarkeit");
        await visibility.GetByRole(AriaRole.Button).ClickAsync();
        await Expect(visibility).ToContainTextAsync("Privat.");

        await SendAsync(Api, HttpMethod.Put, "profile", new { name = (string?)null });
        foreach (var person in people.Values)
        {
            foreach (var book in await GetBooksAsync(person))
                await DeleteAsync(book, person);
            await SendAsync(person, HttpMethod.Put, "profile", new { name = (string?)null });
            person.Dispose();
        }
    }

    /// <summary>Shows a reader who has not rated everything yet.</summary>
    private async Task SaveRecommendationsAsync(HttpClient neighbour)
    {
        var mine = (await GetBooksAsync()).ToDictionary(b => b.GetProperty("title").GetString()!, b => b.GetProperty("id").GetInt32());
        // Only books that the reader does not own can be recommended
        foreach (var title in new[] { "Der Schimmelreiter", "Der Prozess", "Effi Briest" })
            await SendAsync(Api, HttpMethod.Delete, $"books/{mine[title]}");
        var books = SampleBooks().Select(b => JsonSerializer.SerializeToNode(b)!)
            .Where(b => (string?)b["title"] is "Der Schimmelreiter" or "Radetzkymarsch" or "Effi Briest").ToList();
        foreach (var book in books)
            (book["status"], book["lentTo"], book["lentOn"]) = ("Unread", null, null);
        await SendAsync(neighbour, HttpMethod.Post, "import", new { version = 1, books });
        await SendAsync(neighbour, HttpMethod.Put, "books/visibility", new { isPublished = true });
        foreach (var title in new[] { "Traumnovelle", "Krambambuli" })
            await SendAsync(Api, HttpMethod.Put, $"books/{mine[title]}/rating", new { rating = (int?)null });

        var page = await OpenAsync(Desktop);
        await ShowAsync(page, "/empfehlungen", "Für dich");
        await Expect(page.GetByText("Auch von Franz Kafka")).ToBeVisibleAsync();
        await SaveAsync(page, "empfehlungen");
        await SaveAsync(page.Locator("section.card").Filter(new() { HasText = "Noch nicht bewertet" }), "noch-nicht-bewertet");
        await SaveAsync(page.Locator("#geschmack"), "geschmack");

        // The other pictures show the libraries as they were
        foreach (var book in (await GetBooksAsync(neighbour)).Where(b => b.GetProperty("title").GetString()
                     is "Der Schimmelreiter" or "Radetzkymarsch" or "Effi Briest"))
            await DeleteAsync(book, neighbour);
        foreach (var book in await GetBooksAsync())
            await DeleteAsync(book);
        await SendAsync(Api, HttpMethod.Post, "import", new { version = 1, books = SampleBooks() });
    }

    [Test]
    public async Task WelcomeTour()
    {
        var phone = await OpenAsync(Phone);
        await phone.GotoAsync($"{UiBaseUrl}/willkommen");
        await Expect(phone.GetByRole(AriaRole.Heading, new() { Name = "Willkommen bei Bookly" })).ToBeFocusedAsync();
        await phone.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await SaveAsync(phone, "willkommen-start");
        await phone.GetByRole(AriaRole.Link, new() { Name = "Tour starten" }).ClickAsync();
        foreach (var (title, name) in new[] { ("Bücher erkennen", "willkommen"), ("Deine Bibliothek", "willkommen-bibliothek"), ("Bücher in deiner Nähe", "willkommen-naehe") })
        {
            await Expect(phone.GetByRole(AriaRole.Heading, new() { Name = title, Level = 2 })).ToBeFocusedAsync();
            await Expect(phone.Locator(".tour-spot")).ToBeVisibleAsync();
            await phone.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await SaveAsync(phone, name);
            await phone.GetByRole(AriaRole.Link, new() { Name = "Weiter" }).ClickAsync();
        }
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

    /// <summary>The sample library runs without a login, so this picture needs a second UI.</summary>
    [Test]
    public async Task SignIn()
    {
        if (Environment.GetEnvironmentVariable("BOOKLY_LOGIN_UI_URL") is not { Length: > 0 } url)
        {
            Assert.Ignore("BOOKLY_LOGIN_UI_URL fehlt, siehe docs/e2e-tests.md.");
            return;
        }

        var page = await OpenAsync(new() { Width = 390, Height = 844 });
        await page.GotoAsync($"{url.TrimEnd('/')}/anmelden");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Mit Google anmelden" })).ToBeVisibleAsync();
        await SaveAsync(page, "anmelden");

        page = await OpenAsync(DesktopWithHeight(760));
        // The demo brings covers of its own
        await page.Context.UnrouteAllAsync();
        await page.UnrouteAllAsync();
        await page.GotoAsync($"{url.TrimEnd('/')}/demo");
        await Expect(page.GetByText("Änderungen siehst nur du")).ToBeVisibleAsync();
        await Expect(page.GetByText("7 Bücher")).ToBeVisibleAsync();
        await SaveAsync(page, "demo");
    }

    /// <summary>The question after signing in with the iOS app.</summary>
    [Test]
    public async Task Consent()
    {
        if (Environment.GetEnvironmentVariable("BOOKLY_LOGIN_UI_URL") is not { Length: > 0 } url)
        {
            Assert.Ignore("BOOKLY_LOGIN_UI_URL fehlt, siehe docs/e2e-tests.md.");
            return;
        }

        const string Redirect = "io.github.jfuerlinger.bookly:/oauth/callback";
        using var google = new GoogleStandIn();
        var registration = await Api.PostAsJsonAsync($"{url.TrimEnd('/')}/oauth/register",
            new { client_name = "Büchernachbar", redirect_uris = new[] { Redirect } });
        registration.EnsureSuccessStatusCode();
        var client = (await registration.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("client_id").GetString();

        var page = await OpenAsync(new() { Width = 390, Height = 844 });
        // The challenge is the example of RFC 7636
        await page.GotoAsync($"{url.TrimEnd('/')}/oauth/authorize?response_type=code&client_id={client}&redirect_uri={Uri.EscapeDataString(Redirect)}"
            + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256&state=xyz");
        await page.GetByRole(AriaRole.Link, new() { Name = "Mit Google anmelden" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Erlauben" })).ToBeInViewportAsync();
        await SaveAsync(page, "zugriff-erlauben");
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
        if (id.StartsWith('-'))
        {
            // The books of the welcome tour bring their own covers, which are in the public domain
            await route.ContinueAsync();
            return;
        }
        var own = await Api.GetAsync($"/api/library/books/{id}");
        var book = own.IsSuccessStatusCode
            ? await own.Content.ReadFromJsonAsync<JsonElement>()
            : await Api.GetFromJsonAsync<JsonElement>($"/api/library/shared/{id}");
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
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Level = 1 })).ToBeVisibleAsync();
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
        // The space at the sides belongs to the card around the section
        await element.EvaluateAsync("e => { if (e.matches('.panel > *')) e.style.padding = '1.5rem'; }");
        await element.ScreenshotAsync(new() { Path = PicturePath(name), Animations = ScreenshotAnimations.Disabled });
    }

    /// <summary>Covers further down are loaded only when scrolled into view and are not in the picture.</summary>
    private static Task WaitForCoversAsync(IPage page) => page.WaitForFunctionAsync(
        "() => [...document.images].every(i => i.loading === 'lazy' || (i.complete && i.naturalWidth > 0))");

    private static string PicturePath(string name) => SourcePath($"../../docs/benutzerhandbuch/bilder/{name}.png");

    private static string SourcePath(string path, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, path);

    /// <summary>Works against the local API only, which trusts the stated user.</summary>
    private static HttpClient CreateClientFor(string email)
    {
        var client = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
        client.DefaultRequestHeaders.Add("X-Bookly-User", Uri.EscapeDataString(email));
        return client;
    }

    private static async Task SetProfileAsync(HttpClient client, string name, double latitude, double longitude)
    {
        await SendAsync(client, HttpMethod.Put, "profile", new { name });
        await SendAsync(client, HttpMethod.Put, "profile/location", new { place = "Marchtrenk", latitude, longitude });
    }

    private static async Task<int> IdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/library/profile")).GetProperty("id").GetInt32();

    private static async Task SendAsync(HttpClient client, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/library/{path}") { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await client.SendAsync(request);
        Assert.That(response.IsSuccessStatusCode, Is.True, $"{path}: {await response.Content.ReadAsStringAsync()}");
    }

    private static async Task<List<JsonElement>> GetBooksAsync(HttpClient? client = null)
    {
        var page = await (client ?? Api).GetFromJsonAsync<JsonElement>("/api/library/books?take=100");
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    private static async Task DeleteAsync(JsonElement book, HttpClient? client = null) =>
        (await (client ?? Api).DeleteAsync($"/api/library/books/{book.GetProperty("id").GetInt32()}")).EnsureSuccessStatusCode();

    /// <summary>Classics and invented people only. Dates are relative, so the statistics always look alive.</summary>
    private static object[] SampleBooks()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var number = 0;

        return
        [
            Book("Rezepte von Oma", ["Cooking"], "Maria Muster", "Finished", 64, rating: 5, finishedDaysAgo: 200),
            Book("Der Prozess", ["Classic", "Novel"], "Franz Kafka", "Unread", 271),
            Book("Die Verwandlung", ["Classic", "Novel"], "Franz Kafka", "Finished", 80, rating: 4, finishedDaysAgo: 150, isbn: KnownIsbn),
            Book("Effi Briest", ["Classic", "Novel"], "Theodor Fontane", "Wishlist", 354),
            Book("Bergkristall", ["Classic", "Novel"], "Adalbert Stifter", "Finished", 77, rating: 4, finishedDaysAgo: 120),
            Book("Heidis Lehr- und Wanderjahre", ["Children", "Classic"], "Johanna Spyri", "Finished", 240, rating: 5, finishedDaysAgo: 90),
            Book("Der Schimmelreiter", ["Classic", "Novel"], "Theodor Storm", "Unread", 158, lentTo: "Karl"),
            Book("Alice im Wunderland", ["Children", "Fantasy"], "Lewis Carroll", "Finished", 138, rating: 5, finishedDaysAgo: 88),
            Book("Radetzkymarsch", ["Classic", "Historical"], "Joseph Roth", "Wishlist", 416),
            Book("Traumnovelle", ["Classic", "Novel"], "Arthur Schnitzler", "Finished", 112, rating: 3, finishedDaysAgo: 45),
            Book("Krambambuli", ["Classic", "Novel"], "Marie von Ebner-Eschenbach", "Finished", 48, rating: 4, finishedDaysAgo: 40, lentTo: "Anna"),
            Book("Die Welt von Gestern", ["Biography", "History"], "Stefan Zweig", "Reading", 512),
            Book("Schachnovelle", ["Classic", "Novel"], "Stefan Zweig", "Finished", 110, rating: 5, finishedDaysAgo: 10,
                notes: "In einem Rutsch gelesen. Vorher „Die Welt von Gestern“ anfangen!",
                description: "Auf einem Passagierdampfer von New York nach Buenos Aires tritt ein geheimnisvoller Fremder gegen den Schachweltmeister an."),
        ];

        object Book(string title, string[] genres, string author, string status, int pages, int? rating = null, int? finishedDaysAgo = null,
            string? isbn = null, string? lentTo = null, string? notes = null, string? description = null)
        {
            DateOnly? finished = finishedDaysAgo is { } days ? today.AddDays(-days) : null;
            return new
            {
                title,
                authors = new[] { author },
                genres,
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
