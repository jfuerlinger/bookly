using System.Net;
using System.Text;
using Bookly.Contracts;
using Bookly.Ui.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Ui.Tests;

public class LibraryClientTests
{
    private static (LibraryClient Client, StubHandler Handler) Create(
        HttpStatusCode status, string body = "{}", string mediaType = "application/problem+json")
    {
        var handler = new StubHandler(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType),
        });
        return (Create(handler), handler);
    }

    private static LibraryClient Create(HttpMessageHandler handler, WelcomeTour? tour = null) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api") }, TestVisitor.Create(), tour ?? new WelcomeTour(), NullLogger<LibraryClient>.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DuringTheTour_PagesGetSampleBooks_WithoutAskingTheApi()
    {
        var handler = new StubHandler(() => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var page = new Page("http://localhost/?tour=2");
        var tour = new WelcomeTour();
        var client = Create(handler, tour);
        Assert.Null(tour.Step);
        tour.Follow(page);

        Assert.Equal(TourSamples.Library, (await client.ListAsync(new BookQuery(), Ct)).Value!.Items);
        Assert.Equal("Anna", (await client.GetAsync(TourSamples.LentId, Ct)).Value!.LentTo);
        Assert.NotNull((await client.GetSharedAsync(TourSamples.OfferedId, Ct)).Value);
        Assert.False((await client.GetAsync(1, Ct)).IsSuccess);
        Assert.Null(handler.LastUri);

        // Only the page that belongs to the step is part of the tour
        page.Open("http://localhost/stats?tour=2");
        Assert.Null(tour.Step);
    }

    private sealed class Page : Microsoft.AspNetCore.Components.NavigationManager
    {
        public Page(string uri) => Initialize("http://localhost/", uri);
        public void Open(string uri) => Uri = uri;
    }

    [Fact]
    public async Task List_BuildsEscapedQuery()
    {
        var (client, handler) = Create(HttpStatusCode.OK, """{"items":[],"totalCount":0}""", "application/json");

        var result = await client.ListAsync(new BookQuery { Search = "a&b", Status = ReadingStatus.Reading, LentOnly = true }, Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal("?search=a%26b&status=Reading&lentOnly=true&sort=Newest&skip=0&take=24", handler.LastUri!.Query);
    }

    [Fact]
    public async Task Nearby_LeavesOutEmptySearch_AndMissingPeopleAreNoBooks()
    {
        var (client, handler) = Create(HttpStatusCode.OK, """{"items":[],"totalCount":0}""", "application/json");
        var (missing, _) = Create(HttpStatusCode.NotFound);

        await client.FindNearbyAsync(new NearbyQuery { Search = " ", RadiusKm = 10 }, Ct);

        Assert.Equal("?radiusKm=10&skip=0&take=24", handler.LastUri!.Query);
        Assert.Equal("Dieser Benutzer ist nicht (mehr) zu finden.", (await missing.ReadChatAsync(7, 0, 24, Ct)).Error);
    }

    [Fact]
    public async Task ValidationProblem_ExposesFieldErrors()
    {
        var (client, _) = Create(HttpStatusCode.BadRequest, """{"errors":{"title":["Bitte einen Titel eingeben."]}}""");

        var result = await client.AddAsync(new AddBookManuallyRequest(), Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal("Bitte einen Titel eingeben.", result.FieldErrors["title"][0]);
    }

    [Fact]
    public async Task Cover_ReturnsImageOrNull()
    {
        var (client, handler) = Create(HttpStatusCode.OK, "image", "image/jpeg");
        var (missing, _) = Create(HttpStatusCode.NotFound);

        Assert.Equal("image/jpeg", (await client.GetCoverAsync(7, Ct))?.ContentType);
        Assert.Equal("/api/library/books/7/cover", handler.LastUri!.AbsolutePath);
        Assert.Null(await missing.GetCoverAsync(7, Ct));
    }

    [Fact]
    public async Task NotFound_ShowsDetailOfTheApi()
    {
        var (client, _) = Create(HttpStatusCode.NotFound, """{"detail":"Nichts gefunden."}""");

        Assert.Equal("Nichts gefunden.", (await client.ScanAsync("9780306406157", ReadingStatus.Unread, Ct)).Error);
    }

    [Fact]
    public async Task ServerErrorAndOutage_GiveFriendlyMessage()
    {
        var (client, _) = Create(HttpStatusCode.InternalServerError, "<html>stack trace</html>", "text/html");
        Assert.DoesNotContain("stack", (await client.GetStatsAsync(Ct)).Error);

        var offline = Create(new StubHandler(() => throw new HttpRequestException("refused")));
        Assert.Contains("nicht erreichbar", (await offline.GetStatsAsync(Ct)).Error);
    }

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri;
            return Task.FromResult(respond());
        }
    }
}
