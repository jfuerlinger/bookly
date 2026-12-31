using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

[TestFixture]
public class WelcomeTourTests : BooklyPageTest
{
    [Test]
    public async Task NewUser_SeesTheTourOnce()
    {
        await SetWelcomeTourAsync(show: true);
        await Page.GotoAsync(UiBaseUrl);

        foreach (var heading in new[] { "Bücher erkennen", "Deine Bibliothek aufbauen", "Bücher in deiner Nähe" })
        {
            await Expect(Heading(heading)).ToBeVisibleAsync();
            await Page.GetByRole(AriaRole.Link, new() { Name = "Weiter" }).ClickAsync();
        }
        await Expect(Heading("Ausborgen und verborgen")).ToBeFocusedAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Buch scannen" })).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(Heading("Bücher in deiner Nähe")).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Überspringen" }).ClickAsync();
        await Expect(Heading("Meine Bibliothek")).ToBeVisibleAsync();
        await Page.GotoAsync(UiBaseUrl);
        await Expect(Heading("Meine Bibliothek")).ToBeVisibleAsync();
    }

    [Test]
    public async Task Tour_CanBeOpenedAgainFromTheHelp()
    {
        await Page.GotoAsync($"{UiBaseUrl}/hilfe");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Willkommenstour ansehen" }).ClickAsync();
        await Expect(Heading("Bücher erkennen")).ToBeVisibleAsync();
    }

    /// <summary>Safari sizes the drawn covers differently, see BookCard_InSafari_ShowsTheWholeTitle.</summary>
    [Test]
    public async Task Pictures_InSafari_FitTheirFrame()
    {
        await using var safari = await Playwright.Webkit.LaunchAsync();
        var page = await safari.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
        for (var step = 1; step <= 4; step++)
        {
            await page.GotoAsync($"{UiBaseUrl}/willkommen?schritt={step}");
            await Expect(page.GetByText($"Schritt {step} von 4")).ToBeVisibleAsync();
            var fits = await page.Locator(".tour-picture").EvaluateAsync<bool>("""
                async (picture) => {
                  await document.fonts.ready;
                  const frame = picture.getBoundingClientRect();
                  const covers = [...picture.querySelectorAll('.cover')].map((cover) => cover.getBoundingClientRect());
                  return covers.length > 0 && covers.every((c) => Math.abs(c.height - c.width * 1.5) < 1)
                    && [...picture.children].every((child) => {
                      const c = child.getBoundingClientRect();
                      return c.left >= frame.left && c.right <= frame.right && c.top >= frame.top && c.bottom <= frame.bottom;
                    });
                }
                """);
            Assert.That(fits, Is.True, $"Schritt {step}");
        }
    }

    private ILocator Heading(string name) => Page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 1 });
}
