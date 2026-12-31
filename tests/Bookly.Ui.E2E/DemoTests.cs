using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace Bookly.Ui.E2E;

/// <summary>
/// The demo from the login page to its end. Needs a UI with a login (BOOKLY_LOGIN_UI_URL, see docs/e2e-tests.md).
/// Also runs against the public website, because it changes nothing but its own samples.
/// </summary>
[TestFixture]
public class DemoTests : PageTest
{
    private static string Url =>
        Environment.GetEnvironmentVariable("BOOKLY_LOGIN_UI_URL")?.TrimEnd('/') is { Length: > 0 } url ? url : "";

    [SetUp]
    public void NeedsLogin()
    {
        if (Url.Length == 0)
            Assert.Ignore("BOOKLY_LOGIN_UI_URL fehlt, siehe docs/e2e-tests.md.");
    }

    [Test]
    public async Task Visitor_CanTryEverything_WithoutLogin()
    {
        await Page.GotoAsync($"{Url}/anmelden");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Ohne Anmeldung ausprobieren" }).ClickAsync();

        await Expect(Page.GetByText("Änderungen siehst nur du")).ToBeVisibleAsync();
        await Expect(Page.GetByText("7 Bücher")).ToBeVisibleAsync();
        await Expect(Page.Locator(".book-card img").First).ToHaveJSPropertyAsync("complete", true);

        foreach (var (path, text) in new[]
                 {
                     ("entdecken", "Peter Pan"), ("empfehlungen", "Steht auf deiner Merkliste"), ("nachrichten", "Bin fast durch"), ("freunde", "Karl"),
                     ("stats", "Häufigste Autoren"), ("hilfe", "In drei Schritten zum ersten Buch"), ("profil", "Demo beenden"),
                 })
        {
            await Page.GotoAsync($"{Url}/{path}");
            await Expect(Page.GetByText(text).First).ToBeVisibleAsync();
        }

        await Page.GotoAsync($"{Url}/add");
        await Page.GetByLabel("Titel", new() { Exact = true }).FillAsync("Mein Demobuch");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Buch anlegen" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Mein Demobuch" })).ToBeVisibleAsync();
        await Page.GotoAsync(Url);
        await Expect(Page.GetByText("8 Bücher")).ToBeVisibleAsync();

        await Page.GotoAsync($"{Url}/profil");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Demo beenden" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Mit Google anmelden" })).ToBeVisibleAsync();
        await Page.GotoAsync($"{Url}/stats");
        await Expect(Page).ToHaveURLAsync(new Regex("/anmelden"));
    }
}
