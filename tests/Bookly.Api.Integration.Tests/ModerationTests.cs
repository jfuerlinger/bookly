using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;

namespace Bookly.Api.Integration.Tests;

/// <summary>Reports, suspended accounts, limits and deleting an account. <c>Client</c> is the operator here.</summary>
public sealed class ModerationTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Api = "/api/library";

    [Fact]
    public async Task Report_ReachesOnlyTheOperator_WithTheMessagesReceived()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));
        for (var i = 1; i <= 12; i++)
            await SendAsync(bert, annaId, $"Gemein {i:00}");
        await SendAsync(anna, bertId, "Lass das!");
        // Also after blocking the person
        Assert.Equal(HttpStatusCode.OK, (await anna.PutAsync($"{Api}/blocks/{bertId}", null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, await ReportAsync(anna, bertId, new { reason = "Harassment", text = "Hört nicht auf" }));

        var report = Assert.Single((await Client.GetFromJsonAsync<List<ReportDto>>($"{Api}/reports", Ct))!);
        Assert.Equal((bertId, "Bert", "Anna", ReportReason.Harassment, "Hört nicht auf", false),
            (report.PersonId, report.PersonName, report.ReportedBy, report.Reason, report.Text, report.IsSuspended));
        Assert.Equal(10, report.Messages!.Split('\n').Length);
        Assert.EndsWith("Gemein 12", report.Messages);
        Assert.DoesNotContain("Lass das", report.Messages);
        Assert.Equal((true, 1), await OperatorViewAsync(Client));
        Assert.Equal((false, 0), await OperatorViewAsync(anna));

        foreach (var client in new[] { anna, bert })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Api}/reports", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{Api}/reports/{report.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Api}/suspensions", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync($"{Api}/suspensions/{annaId}", null, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{Api}/suspensions/{annaId}", Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{Api}/reports/{report.Id}", Ct)).StatusCode);
        Assert.Empty((await Client.GetFromJsonAsync<List<ReportDto>>($"{Api}/reports", Ct))!);
        var (scope, db) = Factory.CreateDbScope();
        using (scope)
            Assert.Null(Assert.Single(db.Reports).Messages);
    }

    [Fact]
    public async Task Report_IsChecked_AndLimited()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        using var nameless = CreateClientFor("nameless@example.com");
        var bertId = await IdAsync(bert);

        Assert.Equal(HttpStatusCode.BadRequest, await ReportAsync(anna, bertId, new { text = "Kein Grund" }));
        Assert.Equal(HttpStatusCode.BadRequest, await ReportAsync(anna, bertId, new { reason = "Spam", text = new string('x', 1001) }));
        Assert.Equal(HttpStatusCode.NotFound, await ReportAsync(anna, await IdAsync(nameless), new { reason = "Spam" }));
        Assert.Equal(HttpStatusCode.NotFound, await ReportAsync(anna, await IdAsync(anna), new { reason = "Spam" }));

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.OK, await ReportAsync(anna, bertId, new { reason = "Spam" }));
        Assert.Equal(HttpStatusCode.Conflict, await ReportAsync(anna, bertId, new { reason = "Spam" }));
    }

    [Fact]
    public async Task SuspendedAccount_CanDoNothing_AndIsInvisible()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));
        await SendAsync(bert, annaId, "Hallo");

        Assert.Equal(HttpStatusCode.OK, (await Client.PutAsync($"{Api}/suspensions/{bertId}", null, Ct)).StatusCode);

        var refused = await bert.GetAsync($"{Api}/profile", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Contains("gesperrt", await refused.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync($"{Api}/people/{bertId}", Ct)).StatusCode);
        Assert.Empty((await anna.GetFromJsonAsync<List<ConversationDto>>($"{Api}/chats", Ct))!);
        Assert.Equal(bertId, Assert.Single((await Client.GetFromJsonAsync<List<SuspendedPersonDto>>($"{Api}/suspensions", Ct))!).Id);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{Api}/suspensions/{bertId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bert.GetAsync($"{Api}/profile", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PutAsync($"{Api}/suspensions/{await IdAsync(Client)}", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task DeletedAccount_LeavesNothingBehind_AndDoesNotComeBackByItself()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));
        Assert.True((await anna.PostAsJsonAsync($"{Api}/books", new { title = "Momo", authors = new[] { "Ende" } }, Ct)).IsSuccessStatusCode);
        Assert.True((await bert.PostAsJsonAsync($"{Api}/books", new { title = "Regal" }, Ct)).IsSuccessStatusCode);
        await SendAsync(anna, bertId, "Hallo");
        await anna.PutAsync($"{Api}/friends/{bertId}", null, Ct);
        Assert.Equal(HttpStatusCode.OK, await ReportAsync(anna, bertId, new { reason = "Other" }));

        Assert.Equal(HttpStatusCode.NoContent, (await anna.DeleteAsync($"{Api}/account", Ct)).StatusCode);

        // A page that is still open
        Assert.Equal(HttpStatusCode.Forbidden, (await anna.GetAsync($"{Api}/profile", Ct)).StatusCode);
        Assert.Empty((await bert.GetFromJsonAsync<List<ConversationDto>>($"{Api}/chats", Ct))!);
        Assert.Equal(HttpStatusCode.NotFound, (await bert.GetAsync($"{Api}/people/{annaId}", Ct)).StatusCode);
        Assert.Null(Assert.Single((await Client.GetFromJsonAsync<List<ReportDto>>($"{Api}/reports", Ct))!).ReportedBy);
        var (scope, db) = Factory.CreateDbScope();
        using (scope)
        {
            Assert.DoesNotContain(db.Users, u => u.Id == annaId);
            Assert.Equal("Regal", Assert.Single(db.Books).Title);
            Assert.Empty(db.Authors);
            Assert.Empty(db.Messages);
            Assert.Empty(db.Friendships);
        }
    }

    [Fact]
    public async Task OldLogin_DoesNotCreateAnAccount()
    {
        using var client = CreateClientFor("anna@example.com");
        async Task<HttpStatusCode> CallAsync(TimeSpan age)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Api}/profile");
            request.Headers.Add(UserHeader.SignedInAt, $"{(DateTimeOffset.UtcNow - age).ToUnixTimeSeconds()}");
            return (await client.SendAsync(request, Ct)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await CallAsync(TimeSpan.FromHours(1)));
        Assert.Equal(HttpStatusCode.OK, await CallAsync(TimeSpan.FromMinutes(1)));
        Assert.Equal(HttpStatusCode.OK, await CallAsync(TimeSpan.FromHours(1)));
    }

    [Fact]
    public async Task TooManyCalls_AreRefused_ForThisUserOnly()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");

        HttpResponseMessage answer;
        var calls = 0;
        do
        {
            answer = await anna.GetAsync($"{Api}/export", Ct);
        } while (answer.IsSuccessStatusCode && ++calls < 50);

        Assert.Equal(HttpStatusCode.TooManyRequests, answer.StatusCode);
        Assert.NotNull(answer.Headers.RetryAfter);
        Assert.Contains("zu viele Anfragen", await answer.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.OK, (await bert.GetAsync($"{Api}/export", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anna.GetAsync($"{Api}/profile", Ct)).StatusCode);
    }

    private async Task<HttpClient> JoinAsync(string name)
    {
        var client = CreateClientFor($"{name}@example.com");
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{Api}/profile", new { name }, Ct)).StatusCode);
        return client;
    }

    private static async Task<ProfileDto> ProfileAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ProfileDto>($"{Api}/profile", Ct))!;

    private static async Task<int> IdAsync(HttpClient client) => (await ProfileAsync(client)).Id;

    private static async Task<(bool, int)> OperatorViewAsync(HttpClient client)
    {
        var profile = await ProfileAsync(client);
        return (profile.IsOperator, profile.OpenReports);
    }

    private static async Task SendAsync(HttpClient client, int personId, string text) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Api}/chats/{personId}", new { text }, Ct)).StatusCode);

    private static async Task<HttpStatusCode> ReportAsync(HttpClient client, int personId, object report) =>
        (await client.PostAsJsonAsync($"{Api}/people/{personId}/report", report, Ct)).StatusCode;
}
