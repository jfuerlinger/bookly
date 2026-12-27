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
    public async Task FailedScan_CanBeRemovedFromList()
    {
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        foreach (var isbn in new[] { "123", "456" })
        {
            await Page.GetByLabel("oder ISBN eintippen").FillAsync(isbn);
            await Page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();
            await Expect(Page.Locator(".scan-item").Filter(new() { HasText = isbn })).ToContainTextAsync("keine gültige ISBN");
        }

        await Page.GetByRole(AriaRole.Button, new() { Name = "123 entfernen" }).ClickAsync();

        await Expect(Page.Locator(".scan-item")).ToHaveCountAsync(1);
        await Expect(Page.Locator(".scan-item")).ToContainTextAsync("456");
    }

    [Test]
    public async Task ScanPage_IsLinkedInNavigation()
    {
        await Page.GotoAsync(UiBaseUrl);
        await Page.GetByRole(AriaRole.Link, new() { Name = "Scannen", Exact = true }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bücher scannen" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task CameraScan_VibratesAndShowsHint()
    {
        await ShowBarcodeToCameraAsync(Page, "9780135957059");
        await Page.AddInitScriptAsync(
            "window.vibrations = []; Object.defineProperty(Navigator.prototype, 'vibrate', { value: (p) => window.vibrations.push(p) > 0 });");
        await StartCameraAsync();

        var hint = Page.GetByText("ISBN erkannt");
        await Expect(hint).ToBeVisibleAsync(new() { Timeout = 15000 });
        Assert.That(await Page.EvaluateAsync<int[]>("window.vibrations"), Is.EqualTo(new[] { 200 }));
        Assert.That(await Page.EvaluateAsync<int>("window.beeps"), Is.Zero);
        await Expect(hint).ToBeHiddenAsync();
    }

    /// <summary>Safari on the iPhone has no Vibration API.</summary>
    [Test]
    public async Task CameraScan_WithoutVibrationSupport_BeepsAndShowsHint()
    {
        await ShowBarcodeToCameraAsync(Page, "9780135957059");
        await Page.AddInitScriptAsync("delete Navigator.prototype.vibrate;");
        await StartCameraAsync();

        await Expect(Page.GetByText("ISBN erkannt")).ToBeVisibleAsync(new() { Timeout = 15000 });
        Assert.That(await Page.EvaluateAsync<int>("window.beeps"), Is.EqualTo(1));
    }

    private async Task StartCameraAsync()
    {
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Kamera starten" }).ClickAsync();
    }
}
