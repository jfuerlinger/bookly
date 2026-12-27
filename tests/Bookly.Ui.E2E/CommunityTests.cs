using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace Bookly.Ui.E2E;

/// <summary>The user of the page meets a second one, who acts through the API.</summary>
[TestFixture]
public class CommunityTests : BooklyPageTest
{
    [Test]
    public async Task BookNearby_CanBeFound_AskedFor_AndItsOwnerBlocked()
    {
        var name = $"E2E {Guid.NewGuid():N}"[..20];
        var title = UniqueTitle("Angebot");
        using var other = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
        other.DefaultRequestHeaders.Add("X-Bookly-User", Uri.EscapeDataString($"{Guid.NewGuid():N}@example.com"));
        await PutAsync(other, "profile", new { name });
        await PutAsync(other, "profile/location", new { latitude = 48.21, longitude = 14.13 });
        (await other.PostAsJsonAsync("/api/library/books", new { title, isPublished = true })).EnsureSuccessStatusCode();

        await Context.GrantPermissionsAsync(["geolocation"]);
        await Context.SetGeolocationAsync(new() { Latitude = 48.19f, Longitude = 14.11f });
        await Page.GotoAsync($"{UiBaseUrl}/profil");
        await Page.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FillAsync("E2E Tester");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(Page.GetByText("Gespeichert.")).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Aktuellen Standort verwenden" }).ClickAsync();
        await Expect(Page.GetByText("Breite 48,19")).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Entdecken" }).ClickAsync();
        await Page.GetByLabel("Bücher in der Nähe durchsuchen").FillAsync(title);
        await Page.GetByRole(AriaRole.Link, new() { Name = title }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Nachfragen" }).ClickAsync();
        await Expect(Page.GetByLabel($"Nachricht an {name}")).ToHaveValueAsync($"Hallo {name}, würdest du mir „{title}“ borgen?");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Senden" }).ClickAsync();
        await Expect(Page.Locator(".bubble-mine")).ToContainTextAsync(title);

        var chat = (await other.GetFromJsonAsync<JsonElement>("/api/library/chats"))[0];
        (await other.PostAsJsonAsync($"/api/library/chats/{chat.GetProperty("personId")}", new { text = "Klar!" })).EnsureSuccessStatusCode();
        await Expect(Page.GetByText("Klar!")).ToBeVisibleAsync(new() { Timeout = 15000 });

        await Page.GetByRole(AriaRole.Link, new() { Name = name }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sperren" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ja, sperren" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = $"Sperre von {name} aufheben" })).ToBeVisibleAsync();

        await Page.GotoAsync($"{UiBaseUrl}/entdecken?q={Uri.EscapeDataString(title)}");
        await Expect(Page.GetByText("Hier gibt es noch nichts")).ToBeVisibleAsync();
    }

    [Test]
    public async Task ReportedPerson_CanBeSuspended()
    {
        var name = $"E2E {Guid.NewGuid():N}"[..20];
        using var other = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
        other.DefaultRequestHeaders.Add("X-Bookly-User", Uri.EscapeDataString($"{Guid.NewGuid():N}@example.com"));
        await PutAsync(other, "profile", new { name });
        var id = (await other.GetFromJsonAsync<JsonElement>("/api/library/profile")).GetProperty("id").GetInt32();

        await Page.GotoAsync($"{UiBaseUrl}/person/{id}");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Melden" }).ClickAsync();
        await Page.GetByLabel("Grund").SelectOptionAsync("Spam");
        await Page.GetByLabel("Was ist passiert?").FillAsync("Nur Werbung");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Meldung abschicken" }).ClickAsync();
        await Expect(Page.GetByText("Danke, die Meldung")).ToBeVisibleAsync();

        // The user of the page is also the operator
        await Page.GotoAsync($"{UiBaseUrl}/profil");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Meldungen" }).ClickAsync();
        var report = Page.GetByRole(AriaRole.Article, new() { Name = $"Meldung über {name}" });
        await Expect(report).ToContainTextAsync("Nur Werbung");
        await report.GetByRole(AriaRole.Button, new() { Name = "Konto sperren" }).ClickAsync();
        await Expect(report).ToContainTextAsync("Konto gesperrt");
        await report.GetByRole(AriaRole.Button, new() { Name = "Erledigt" }).ClickAsync();
        await Expect(report).ToHaveCountAsync(0);

        Assert.That((await other.GetAsync("/api/library/profile")).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    private static async Task PutAsync(HttpClient client, string path, object body) =>
        (await client.PutAsJsonAsync($"/api/library/{path}", body)).EnsureSuccessStatusCode();
}
