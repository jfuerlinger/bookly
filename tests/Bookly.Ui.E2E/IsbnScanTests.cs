using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    public async Task Isbn_IsCopiedOnClick()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByLabel("oder ISBN eintippen").FillAsync("123");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "ISBN 123 kopieren" }).ClickAsync();

        var confirmation = Page.GetByText("Kopiert", new() { Exact = true });
        await Expect(confirmation).ToBeVisibleAsync();
        Assert.That(await Page.EvaluateAsync<string>("navigator.clipboard.readText()"), Is.EqualTo("123"));
        await Expect(confirmation).ToBeHiddenAsync();
    }

    [Test]
    public async Task Isbn_WithoutClipboard_SaysSo()
    {
        await Page.AddInitScriptAsync("navigator.clipboard.writeText = () => Promise.reject(new Error('denied'));");
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByLabel("oder ISBN eintippen").FillAsync("123");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hinzufügen" }).ClickAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "ISBN 123 kopieren" }).ClickAsync();

        await Expect(Page.GetByText("Kopieren nicht möglich")).ToBeVisibleAsync();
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

    /// <summary>Safari on the iPhone asks for permission on every new request, unless a capture is still running.</summary>
    [Test]
    public async Task CameraRestart_OnIPhone_ReusesCameraWithoutNewRequest()
    {
        await ShowBarcodeToCameraAsync(Page, "9780135957059");
        await Page.AddInitScriptAsync("navigator.standalone = true;");
        await StartCameraAsync();
        await Expect(Page.GetByText("ISBN erkannt")).ToBeVisibleAsync(new() { Timeout = 15000 });
        await StopCameraAsync();
        Assert.That(await Page.EvaluateAsync<bool>("window.cameraTrack.enabled"), Is.False);

        // Leaving the page must not cost the permission either
        await Page.GetByRole(AriaRole.Link, new() { Name = "Statistik", Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Scannen", Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Kamera starten" }).ClickAsync();

        await Expect(Page.GetByText("ISBN erkannt")).ToBeVisibleAsync(new() { Timeout = 15000 });
        Assert.That(await Page.EvaluateAsync<int>("window.cameraRequests"), Is.EqualTo(1));
    }

    [Test]
    public async Task CameraStop_OnIPhone_TurnsCameraOffAfterFiveMinutes()
    {
        await Page.Clock.InstallAsync();
        await ShowBarcodeToCameraAsync(Page, "9780135957059");
        await Page.AddInitScriptAsync("navigator.standalone = true;");
        await StartCameraAsync();
        await StopCameraAsync();
        Assert.That(await Page.EvaluateAsync<string>("window.cameraTrack.readyState"), Is.EqualTo("live"));
        await Expect(Page.GetByText("Die Kamera bleibt noch bis zu 5 Minuten bereit")).ToBeVisibleAsync();

        await Page.Clock.FastForwardAsync("05:01");

        Assert.That(await Page.EvaluateAsync<string>("window.cameraTrack.readyState"), Is.EqualTo("ended"));
    }

    [Test]
    public async Task CameraStop_OnOtherDevices_TurnsCameraOffAtOnce()
    {
        await ShowBarcodeToCameraAsync(Page, "9780135957059");
        await StartCameraAsync();
        await StopCameraAsync();

        Assert.That(await Page.EvaluateAsync<string>("window.cameraTrack.readyState"), Is.EqualTo("ended"));
    }

    [Test]
    public async Task LibrarySearch_ByBarcode_ShowsOwnBookAndTurnsCameraOff()
    {
        const string isbn = "9783161484100";
        using var api = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
        var response = await api.PostAsJsonAsync("/api/library/books", new { title = UniqueTitle("Strichcode"), isbn });
        response.EnsureSuccessStatusCode();
        var book = await response.Content.ReadFromJsonAsync<JsonElement>();

        try
        {
            await ShowBarcodeToCameraAsync(Page, isbn);
            await Page.GotoAsync($"{UiBaseUrl}/?filter=Lent");
            await Page.GetByRole(AriaRole.Button, new() { Name = "Strichcode scannen und suchen" }).ClickAsync();

            await Expect(Page.GetByLabel("Bibliothek durchsuchen")).ToHaveValueAsync(isbn, new() { Timeout = 15000 });
            await Expect(Page.GetByRole(AriaRole.Link, new() { Name = book.GetProperty("title").GetString() })).ToBeVisibleAsync();
            await Expect(Page.GetByText("1 Buch", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(Page.GetByLabel("Kamerabild")).ToBeHiddenAsync();
            await Page.WaitForFunctionAsync("window.cameraTrack.readyState === 'ended'");

            await Page.GetByLabel("Bibliothek durchsuchen").FillAsync("3-16-148410-X");
            await Expect(Page).ToHaveURLAsync(new Regex("q=3-16-148410-X"));
            await Expect(Page.GetByText("1 Buch", new() { Exact = true })).ToBeVisibleAsync();
        }
        finally
        {
            await api.DeleteAsync($"/api/library/books/{book.GetProperty("id").GetInt32()}");
        }
    }

    private async Task StopCameraAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Kamera beenden" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Kamera starten" })).ToBeVisibleAsync();
        await Page.WaitForFunctionAsync("!window.cameraTrack.enabled || window.cameraTrack.readyState === 'ended'");
    }

    private async Task StartCameraAsync()
    {
        await Page.GotoAsync($"{UiBaseUrl}/scan");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Kamera starten" }).ClickAsync();
    }
}
