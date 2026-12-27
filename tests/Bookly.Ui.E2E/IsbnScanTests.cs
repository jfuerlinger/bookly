using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

[TestFixture]
public class IsbnScanTests : BooklyPageTest
{
    [Test]
    public async Task ValidIsbn_ShowsBookOrOffersManualEntry()
    {
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByLabel("oder ISBN eintippen").FillAsync("9780135957059");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();

        // The external catalogs may be unreachable, so both outcomes are fine
        var outcome = Page.Locator(".scan-item").GetByText("Aufgenommen")
            .Or(Page.Locator(".scan-item").GetByText("War schon da"))
            .Or(Page.GetByRole(AriaRole.Link, new() { Name = "Von Hand eintragen" }));
        await Expect(outcome).ToBeVisibleAsync(new() { Timeout = 30000 });
    }

    [Test]
    public async Task InvalidIsbn_ShowsError()
    {
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByLabel("oder ISBN eintippen").FillAsync("123");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();

        await Expect(Page.Locator(".scan-item")).ToContainTextAsync("keine gültige ISBN");
    }

    [Test]
    public async Task ScanPage_IsLinkedInNavigation()
    {
        await Page.GotoAsync(UiBaseUrl);
        await Page.GetByRole(AriaRole.Link, new() { Name = "Scannen", Exact = true }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bücher scannen" })).ToBeVisibleAsync();
    }
}
