using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

[TestFixture]
public class LibraryFlowTests : BooklyPageTest
{
    [Test]
    public async Task Book_CanBeAdded_Rated_Lent_Found_AndDeleted()
    {
        var title = UniqueTitle("Kochbuch");

        await Page.GotoAsync($"{UiBaseUrl}/add");
        await Page.GetByLabel("Titel", new() { Exact = true }).FillAsync(title);
        await Page.GetByLabel("Autoren").FillAsync("Oma; Opa");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Buch anlegen" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = title })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Gelesen", Exact = true }).ClickAsync();
        await Expect(Page.GetByText("Fertig gelesen am")).ToBeVisibleAsync();

        await Page.GetByLabel("Verleihen an").FillAsync("Anna");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Verleihen" }).ClickAsync();
        await Expect(Page.GetByText("Verliehen an")).ToBeVisibleAsync();

        await Page.GotoAsync(UiBaseUrl);
        await Page.GetByLabel("Bibliothek durchsuchen").FillAsync(title);
        await Page.GetByRole(AriaRole.Link, new() { Name = title }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/book/[0-9]+$"));

        await Page.GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ja, löschen" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Meine Bibliothek" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Help_OpensManual_AndItsChapters()
    {
        await Page.GotoAsync(UiBaseUrl);
        await Page.GetByRole(AriaRole.Link, new() { Name = "Hilfe", Exact = true }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bookly Benutzerhandbuch" })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Bücher finden" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bücher finden" })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/hilfe/finden$"));
    }

    [TestCase(1280, ".app-bar")]
    [TestCase(390, ".app-nav")]
    public async Task LostConnection_ShowsOnlyThinLightInNavigation_UntilItIsBack(int width, string bar)
    {
        await Page.SetViewportSizeAsync(width, 800);
        var connection = await ControlConnectionAsync(Page);
        await Page.GotoAsync(UiBaseUrl);
        // Blazor moves the focus to the heading once the page is open
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Meine Bibliothek" })).ToBeFocusedAsync();
        var search = Page.GetByLabel("Bibliothek durchsuchen");
        await search.FocusAsync();
        Task<string> LightAsync() => Page.Locator(bar).EvaluateAsync<string>(
            "e => { const s = getComputedStyle(e, '::after'); return `${s.content} ${s.height} ${s.bottom} ${s.animationName}`; }");

        await connection.BreakAsync();
        await Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Verbindung wird wiederhergestellt" })).ToHaveCountAsync(1);
        Assert.That(await LightAsync(), Is.EqualTo("\"\" 2px 0px scanner"));
        await Expect(Page.Locator("dialog[open]")).ToHaveCountAsync(0);
        await Expect(Page.Locator("main")).ToHaveJSPropertyAsync("inert", true);
        Assert.That(await Page.EvaluateAsync<bool>("document.documentElement.scrollWidth > innerWidth"), Is.False);

        connection.Restore();
        await Expect(Page.Locator("main")).ToHaveJSPropertyAsync("inert", false, new() { Timeout = 15_000 });
        Assert.That(await LightAsync(), Does.StartWith("none"));
        await Expect(search).ToBeFocusedAsync();
        await search.FillAsync(UniqueTitle("gibt es nicht"));
        await Expect(Page).ToHaveURLAsync(new Regex("q="));
    }

    [Test]
    public async Task Navigation_OnPhone_KeepsSpaceAroundLabels()
    {
        await Page.SetViewportSizeAsync(360, 740);
        await Page.GotoAsync(UiBaseUrl);
        await Expect(Page.Locator(".app-nav a")).ToHaveCountAsync(5);

        var smallestSpace = await Page.EvaluateAsync<double>("""
            async () => {
              await document.fonts.ready;
              return Math.min(...[...document.querySelectorAll('.app-nav a')].flatMap((link) => {
                const button = link.getBoundingClientRect();
                const label = link.querySelector('span').getBoundingClientRect();
                return [label.left - button.left, button.right - label.right];
              }));
            }
            """);

        // About 8 px, a little less where the browser rounds the width of each letter to whole pixels
        Assert.That(smallestSpace, Is.GreaterThanOrEqualTo(7.5));
    }

    [Test]
    public async Task Filters_OnPhone_StayOnOneLineAndAreReachable()
    {
        await Page.SetViewportSizeAsync(360, 740);
        await Page.GotoAsync(UiBaseUrl);
        var first = Page.GetByRole(AriaRole.Button, new() { Name = "Alle", Exact = true });
        var last = Page.GetByRole(AriaRole.Button, new() { Name = "Veröffentlicht", Exact = true });

        await last.ScrollIntoViewIfNeededAsync();
        await Expect(last).ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.That((await last.BoundingBoxAsync())!.Y, Is.EqualTo((await first.BoundingBoxAsync())!.Y));

        await last.ClickAsync();
        await Expect(last).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.That(await Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), Is.True);
    }

    [Test]
    public async Task Cover_IsShownCompletely()
    {
        var title = UniqueTitle("Quadratisch");
        const string square = """<svg xmlns="http://www.w3.org/2000/svg" width="300" height="300"><rect width="300" height="300" fill="teal"/></svg>""";
        await Page.RouteAsync("**/covers/*", route => route.FulfillAsync(new() { ContentType = "image/svg+xml", Body = square }));
        var import = await Page.APIRequest.PostAsync($"{ApiBaseUrl}/api/library/import", new()
        {
            DataObject = new
            {
                version = 1,
                books = new[] { new { title, metadataSource = "e2e", coverLargeUrl = "https://books.google.com/e2e" } },
            },
        });
        Assert.That(import.Ok, Is.True);

        await Page.GotoAsync($"{UiBaseUrl}/?q={Uri.EscapeDataString(title)}");

        var cover = Page.Locator(".book-card .cover img");
        await Expect(cover).ToHaveJSPropertyAsync("naturalWidth", 300);
        await Expect(cover).ToHaveCSSAsync("object-fit", "contain");
    }

    /// <summary>Safari once drew the cover wider than its column and cut off the title below it.</summary>
    [Test]
    public async Task BookCard_InSafari_ShowsTheWholeTitle()
    {
        var title = UniqueTitle("Ein langer Titel in Safari");
        var import = await Page.APIRequest.PostAsync($"{ApiBaseUrl}/api/library/import", new()
        {
            DataObject = new { version = 1, books = new[] { new { title, metadataSource = "e2e" } } },
        });
        Assert.That(import.Ok, Is.True);

        await using var safari = await Playwright.Webkit.LaunchAsync();
        var page = await safari.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
        await page.GotoAsync($"{UiBaseUrl}/?q={Uri.EscapeDataString(title)}");
        var card = page.Locator(".book-card");
        await Expect(card).ToHaveCountAsync(1);

        var size = await card.EvaluateAsync<double[]>("""
            async (card) => {
              await document.fonts.ready;
              const title = card.querySelector('.book-title');
              return [
                card.querySelector('.cover').getBoundingClientRect().width - card.getBoundingClientRect().width,
                title.getBoundingClientRect().height / parseFloat(getComputedStyle(title).lineHeight),
              ];
            }
            """);
        Assert.That(size[0], Is.EqualTo(0).Within(0.5), "Cover breiter als die Spalte");
        Assert.That(size[1], Is.EqualTo(2).Within(0.05), "Titel braucht zwei volle Zeilen");
    }

    [Test]
    public async Task Stats_ShowKeyFigures()
    {
        await Page.GotoAsync($"{UiBaseUrl}/stats");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Statistik" })).ToBeVisibleAsync();
        await Expect(Page.GetByText("Bücher im Regal")).ToBeVisibleAsync();
    }
}
