using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

[TestFixture]
public class WelcomeTourTests : BooklyPageTest
{
    private static readonly (string Title, string Target)[] Steps =
    [
        ("Bücher erkennen", "[data-tour=scan]"),
        ("Deine Bibliothek aufbauen", ".book-card"),
        ("Bücher in deiner Nähe", "[data-tour=radius]"),
        ("Buch ausborgen", "[data-tour=ask]"),
        ("Buch verborgen", "[data-tour=lending]"),
        ("Dein Standort", "[data-tour=location]"),
    ];

    [Test]
    public async Task NewUser_IsLedOverTheRealPages_Once()
    {
        await SetWelcomeTourAsync(show: true);
        await Page.GotoAsync(UiBaseUrl);

        await WalkThroughAsync(Page);

        await Page.GoBackAsync();
        await Expect(Title(Page, "Buch verborgen")).ToBeVisibleAsync();
        await Page.ReloadAsync();
        await Expect(Title(Page, "Buch verborgen")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator(".tour")).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Meine Bibliothek" })).ToBeVisibleAsync();

        await Page.GotoAsync(UiBaseUrl);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Meine Bibliothek" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task SampleBooks_AreOnlyThereDuringTheTour()
    {
        await Page.GotoAsync($"{UiBaseUrl}/hilfe");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Willkommenstour ansehen" }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Tour starten" }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Weiter" }).ClickAsync();

        var sample = Page.Locator("a.book-card[href='book/-1']");
        await Expect(sample).ToBeVisibleAsync();
        // The covers are files of Bookly itself and really load
        await Page.WaitForFunctionAsync("() => [...document.images].length > 3 && [...document.images].every(i => i.complete && i.naturalWidth > 100)");
        Assert.That(await Page.EvaluateAsync<bool>("() => document.querySelector('main').inert"), Is.True);

        await Page.GetByRole(AriaRole.Link, new() { Name = "Überspringen" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Meine Bibliothek" })).ToBeVisibleAsync();
        await Expect(sample).ToHaveCountAsync(0);
        Assert.That(await Page.EvaluateAsync<bool>("() => document.querySelector('main').inert"), Is.False);
    }

    [Test]
    public async Task Tour_FitsAPhone_InSafari()
    {
        await using var safari = await Playwright.Webkit.LaunchAsync();
        var page = await safari.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 664 } });
        await page.GotoAsync($"{UiBaseUrl}/willkommen");

        await WalkThroughAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Hier eintragen" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/profil$"));
        await Expect(page.Locator(".tour")).ToHaveCountAsync(0);
    }

    /// <summary>In every step the spotlight is on its element, and the explanation beside it does not cover it.</summary>
    private async Task WalkThroughAsync(IPage page)
    {
        await Expect(Title(page, "Willkommen bei Bookly")).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Tour starten" }).ClickAsync();
        foreach (var (title, target) in Steps)
        {
            await Expect(Title(page, title)).ToBeFocusedAsync();
            await page.WaitForFunctionAsync("""
                (selector) => {
                  const box = (element) => element.getBoundingClientRect();
                  const target = document.querySelector(selector);
                  const spot = document.querySelector('.tour-spot');
                  if (!target || spot.hidden)
                    return false;
                  const [t, s, c] = [box(target), box(spot), box(document.querySelector('.tour-card'))];
                  return s.left <= t.left && s.right >= t.right && s.top <= t.top && s.bottom >= t.bottom
                    && c.left >= 0 && c.right <= innerWidth && c.top >= 0 && c.bottom <= innerHeight
                    && (c.top >= s.bottom || c.bottom <= s.top || c.left >= s.right || c.right <= s.left);
                }
                """, target, new() { Timeout = 10000 });
            if (title != Steps[^1].Title)
                await page.GetByRole(AriaRole.Link, new() { Name = "Weiter" }).ClickAsync();
        }
    }

    private static ILocator Title(IPage page, string name) => page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Heading, new() { Name = name, Level = 2, Exact = true });
}
