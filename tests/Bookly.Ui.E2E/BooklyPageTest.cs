using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace Bookly.Ui.E2E;

public abstract class BooklyPageTest : PageTest
{
    protected static string UiBaseUrl => Environment.GetEnvironmentVariable("BOOKLY_UI_URL") ?? "http://localhost:5044";
    protected static string ApiBaseUrl => Environment.GetEnvironmentVariable("BOOKLY_API_URL") ?? "http://localhost:5199";

    public override BrowserNewContextOptions ContextOptions() => new() { IgnoreHTTPSErrors = true };

    /// <summary>In a new database the library would open with the tour.</summary>
    [OneTimeSetUp]
    public Task SkipWelcomeTourAsync() => SetWelcomeTourAsync(show: false);

    protected static async Task SetWelcomeTourAsync(bool show)
    {
        using var api = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
        (await api.PutAsJsonAsync("/api/library/profile/welcome-tour", new { show })).EnsureSuccessStatusCode();
    }

    /// <summary>Unique per run, because the tests share the library of the running application.</summary>
    protected static string UniqueTitle(string name) => $"E2E {name} {Guid.NewGuid():N}";

    /// <summary>Replaces the camera by a canvas that shows the ISBN as an EAN-13 barcode, and counts beeps.</summary>
    protected static Task ShowBarcodeToCameraAsync(IPage page, string isbn) => page.AddInitScriptAsync($$"""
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

    /// <summary>Makes the connection to the server breakable. Call it before opening a page.</summary>
    protected static async Task<ServerConnection> ControlConnectionAsync(IPage page)
    {
        var connection = new ServerConnection();
        await page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            socket.ConnectToServer();
            connection.Socket = socket;
        });
        await page.RouteAsync(new Regex("/_blazor/negotiate"), route => connection.IsDown ? route.AbortAsync() : route.ContinueAsync());
        return connection;
    }

    protected sealed class ServerConnection
    {
        internal IWebSocketRoute? Socket { get; set; }
        internal bool IsDown { get; private set; }

        public async Task BreakAsync()
        {
            IsDown = true;
            await Socket!.CloseAsync();
        }

        public void Restore() => IsDown = false;
    }
}
