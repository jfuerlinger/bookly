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

    private ILocator Heading(string name) => Page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 1 });
}
