using System.Text.Json;

namespace Bookly.Ui.E2E;

/// <summary>The CLI goes the same way as from outside: through the UI's address to the internal API.</summary>
[TestFixture]
public class CommandLineTests : BooklyPageTest
{
    [Test]
    public async Task BookAddedByCli_ShowsInTheLibrary_UntilDeleted()
    {
        var title = UniqueTitle("CLI");
        var added = await BooklyCli.RunAsync(UiBaseUrl, "book", "add-manual", title, "--author", "Kommando Zeile", "--output", "json");
        Assert.That(added.ExitCode, Is.Zero, added.Error);
        var id = JsonDocument.Parse(added.Output).RootElement.GetProperty("id").ToString();

        await Page.GotoAsync($"{UiBaseUrl}/?q={Uri.EscapeDataString(title)}");
        await Expect(Page.GetByRole(Microsoft.Playwright.AriaRole.Link, new() { Name = title })).ToBeVisibleAsync();

        var deleted = await BooklyCli.RunAsync(UiBaseUrl, "book", "delete", id, "--force");
        Assert.That(deleted.ExitCode, Is.Zero, deleted.Error);
        Assert.That((await BooklyCli.RunAsync(UiBaseUrl, "book", "get", id)).ExitCode, Is.EqualTo(1));
    }
}
