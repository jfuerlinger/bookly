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
        await ShowBarcodeToCameraAsync("9780135957059");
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
        await ShowBarcodeToCameraAsync("9780135957059");
        await Page.AddInitScriptAsync("delete Navigator.prototype.vibrate;");
        await StartCameraAsync();

        await Expect(Page.GetByText("ISBN erkannt")).ToBeVisibleAsync(new() { Timeout = 15000 });
        Assert.That(await Page.EvaluateAsync<int>("window.beeps"), Is.EqualTo(1));
    }

    /// <summary>Safari on the iPhone asks for permission on every new request, unless a capture is still running.</summary>
    [Test]
    public async Task CameraRestart_OnIPhone_ReusesCameraWithoutNewRequest()
    {
        await ShowBarcodeToCameraAsync("9780135957059");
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
        await ShowBarcodeToCameraAsync("9780135957059");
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
        await ShowBarcodeToCameraAsync("9780135957059");
        await StartCameraAsync();
        await StopCameraAsync();

        Assert.That(await Page.EvaluateAsync<string>("window.cameraTrack.readyState"), Is.EqualTo("ended"));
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

    /// <summary>Replaces the camera by a canvas that shows the ISBN as an EAN-13 barcode, and counts beeps.</summary>
    private Task ShowBarcodeToCameraAsync(string isbn) => Page.AddInitScriptAsync($$"""
        window.beeps = 0;
        window.cameraRequests = 0;
        const startOscillator = OscillatorNode.prototype.start;
        OscillatorNode.prototype.start = function (...args) {
          window.beeps++;
          return startOscillator.apply(this, args);
        };
        navigator.mediaDevices.getUserMedia = async () => {
          const left = ['0001101', '0011001', '0010011', '0111101', '0100011', '0110001', '0101111', '0111011', '0110111', '0001011'];
          const right = left.map((code) => code.replace(/./g, (bit) => 1 - bit));
          const mirrored = right.map((code) => [...code].reverse().join(''));
          const digits = [...'{{isbn}}'].map(Number);
          // An ISBN always starts with 9, which is encoded by this order of the left half
          const half = digits.slice(1, 7).map((d, i) => ('LGGLGL'[i] === 'L' ? left : mirrored)[d]).join('');
          const bars = `101${half}01010${digits.slice(7).map((d) => right[d]).join('')}101`;
          const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: 480 });
          const context = canvas.getContext('2d');
          // A canvas stream only delivers frames while something is drawn
          setInterval(() => {
            context.fillStyle = '#fff';
            context.fillRect(0, 0, 640, 480);
            context.fillStyle = '#000';
            [...bars].forEach((bar, i) => bar === '1' && context.fillRect(130 + i * 4, 180, 4, 120));
          }, 50);
          const stream = canvas.captureStream();
          window.cameraRequests++;
          window.cameraTrack = stream.getVideoTracks()[0];
          return stream;
        };
        """);
}
