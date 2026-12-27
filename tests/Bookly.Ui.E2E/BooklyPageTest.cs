using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace Bookly.Ui.E2E;

public abstract class BooklyPageTest : PageTest
{
    protected static string UiBaseUrl => Environment.GetEnvironmentVariable("BOOKLY_UI_URL") ?? "http://localhost:5044";
    protected static string ApiBaseUrl => Environment.GetEnvironmentVariable("BOOKLY_API_URL") ?? "http://localhost:5199";

    public override BrowserNewContextOptions ContextOptions() => new() { IgnoreHTTPSErrors = true };

    /// <summary>Unique per run, because the tests share the library of the running application.</summary>
    protected static string UniqueTitle(string name) => $"E2E {name} {Guid.NewGuid():N}";
}
