using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Demo;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Api.Integration.Tests;

/// <summary>Visitors without an account work with samples and never meet the users.</summary>
public sealed class DemoTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Api = "/api/library";

    private HttpClient Visitor(string? id = null)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Add(UserHeader.Demo, id ?? Guid.NewGuid().ToString("N"));
        return client;
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<T>($"{Api}/{path}", Ct))!;

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    [Fact]
    public async Task EveryArea_ShowsSamples()
    {
        using var visitor = Visitor();

        var books = await GetAsync<PagedResult<BookDto>>(visitor, "books");
        Assert.Equal(7, books.TotalCount);
        Assert.Equal("Alice im Wunderland", books.Items[0].Title);
        Assert.Equal(DateTimeKind.Utc, books.Items[0].CreatedAtUtc.Kind);
        foreach (var book in books.Items.Where(b => b.CoverLargeUrl is not null))
            Assert.Equal("image/jpeg", (await visitor.GetAsync($"{Api}/books/{book.Id}/cover", Ct)).Content.Headers.ContentType?.MediaType);

        Assert.Equal(1, (await GetAsync<PagedResult<BookDto>>(visitor, "books?search=conan+doyle")).TotalCount);
        Assert.Equal(1, (await GetAsync<PagedResult<BookDto>>(visitor, "books?lentOnly=true")).TotalCount);
        foreach (var sort in Enum.GetValues<BookSort>())
            Assert.Equal(7, (await GetAsync<PagedResult<BookDto>>(visitor, $"books?sort={sort}")).TotalCount);

        var stats = await GetAsync<LibraryStatsDto>(visitor, "stats");
        Assert.Equal((6, 4, 1), (stats.OwnedBooks, stats.Finished, stats.Lent));
        var profile = await GetAsync<ProfileDto>(visitor, "profile");
        Assert.Equal(("Maria", 1, 1, false, false),
            (profile.Name, profile.UnreadMessages, profile.FriendRequests, profile.IsOperator, profile.ShowWelcomeTour));
        Assert.Equal(5, (await GetAsync<PagedResult<SharedBookDto>>(visitor, "nearby?radiusKm=50")).TotalCount);
        Assert.Equal(
            [("Peter Pan", "Steht auf deiner Merkliste"), ("Das Zeichen der Vier", "Klassiker, wie „Die Verwandlung“")],
            (await GetAsync<PagedResult<RecommendationDto>>(visitor, "recommendations")).Items.Select(r => (r.Book.Title, r.Reason)));
        var taste = await GetAsync<TasteDto>(visitor, "taste");
        Assert.Equal((3, 1), (taste.RatedBooks, taste.UnratedBooks));
        Assert.Equal(2, (await GetAsync<List<PersonDto>>(visitor, "friends")).Count);
        Assert.Single(await GetAsync<List<ConversationDto>>(visitor, "chats"));
        Assert.Equal(7, (await GetAsync<LibraryExport>(visitor, "export")).Books.Count);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"{Api}/reports", Ct)).StatusCode);
    }

    /// <summary>PostgreSQL can do more than SQLite, so a new query may work for users and fail in the demo.</summary>
    [Fact]
    public async Task EveryReadingEndpoint_WorksInTheDemo()
    {
        using var visitor = Visitor();
        var book = (await GetAsync<PagedResult<BookDto>>(visitor, "books")).Items[0].Id;
        var author = (await GetAsync<PagedResult<AuthorDto>>(visitor, "authors")).Items[0].Id;
        var person = (await GetAsync<List<PersonDto>>(visitor, "friends"))[0].Id;
        var shared = (await GetAsync<PagedResult<SharedBookDto>>(visitor, "nearby")).Items[0].Id;

        var paths = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/'))
            .Where(path => path.StartsWith(Api, StringComparison.Ordinal))
            .Select(path => path.Replace("/books/{id:int}", $"/books/{book}").Replace("/authors/{id:int}", $"/authors/{author}")
                .Replace("/shared/{id:int}", $"/shared/{shared}").Replace("{id:int}", $"{person}"))
            .ToList();

        Assert.True(paths.Count > 10);
        foreach (var path in paths)
        {
            var answer = await visitor.GetAsync($"{path}?search=anna", Ct);
            Assert.True(answer.IsSuccessStatusCode || path.EndsWith("/reports") || path.EndsWith("/suspensions") || path.EndsWith("/places"),
                $"{path}: {answer.StatusCode}");
            Assert.NotEqual(HttpStatusCode.InternalServerError, answer.StatusCode);
        }
    }

    [Fact]
    public async Task Changes_StayWithTheVisitor()
    {
        using var visitor = Visitor();
        using var other = Visitor();
        using var anna = CreateClientFor("anna@example.com");
        await ReadAsync<ProfileDto>(await anna.PutAsJsonAsync($"{Api}/profile", new ProfileInput { Name = "Maria" }, Ct));

        var book = await ReadAsync<BookDto>(await visitor.PostAsJsonAsync($"{Api}/books", new AddBookManuallyRequest { Title = "Momo", Authors = ["Ende"] }, Ct));
        await ReadAsync<BookDto>(await visitor.PutAsJsonAsync($"{Api}/books/{book.Id}", BookInput.From(book) with { Title = "Momo 2" }, Ct));
        var friend = (await GetAsync<List<PersonDto>>(visitor, "friends")).Single(f => f.Relationship == Relationship.RequestReceived);
        Assert.Equal(Relationship.Friend, (await ReadAsync<PersonDto>(await visitor.PutAsync($"{Api}/friends/{friend.Id}", null, Ct))).Relationship);
        await ReadAsync<MessageDto>(await visitor.PostAsJsonAsync($"{Api}/chats/{friend.Id}", new MessageInput { Text = "Hallo" }, Ct));
        await ReadAsync<ProfileDto>(await visitor.PutAsJsonAsync($"{Api}/profile/welcome-tour", new WelcomeTourInput { Show = true }, Ct));

        Assert.Equal(1, (await GetAsync<PagedResult<BookDto>>(visitor, "books?search=momo")).TotalCount);
        Assert.Equal(0, (await GetAsync<PagedResult<BookDto>>(other, "books?search=momo")).TotalCount);
        Assert.Equal(0, (await GetAsync<PagedResult<BookDto>>(anna, "books")).TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync($"{Api}/people/{friend.Id}", Ct)).StatusCode);

        var (scope, db) = Factory.CreateDbScope();
        using (scope)
        {
            Assert.Equal("anna@example.com", (await db.Users.SingleAsync(Ct)).Email);
            Assert.False(await db.Books.AnyAsync(Ct) || await db.Messages.AnyAsync(Ct) || await db.Friendships.AnyAsync(Ct));
        }
    }

    [Fact]
    public async Task Users_AreInvisibleForVisitors()
    {
        using var anna = CreateClientFor("anna@example.com");
        var me = await ReadAsync<ProfileDto>(await anna.PutAsJsonAsync($"{Api}/profile", new ProfileInput { Name = "Echte Anna" }, Ct));
        var book = await ReadAsync<BookDto>(await anna.PostAsJsonAsync($"{Api}/books", new AddBookManuallyRequest { Title = "Tagebuch" }, Ct));
        await anna.PutAsJsonAsync($"{Api}/books/visibility", new VisibilityInput { IsPublished = true }, Ct);
        using var visitor = Visitor();
        // Stating a user as well does not help
        visitor.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode("anna@example.com"));

        Assert.Equal(0, (await GetAsync<PagedResult<PersonDto>>(visitor, "people?search=echte")).TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"{Api}/people/{me.Id}", Ct)).StatusCode);
        Assert.NotEqual("Tagebuch", (await GetAsync<PagedResult<BookDto>>(visitor, "books")).Items.SingleOrDefault(b => b.Id == book.Id)?.Title);
        Assert.Equal(0, (await GetAsync<PagedResult<SharedBookDto>>(visitor, "nearby?radiusKm=500&search=tagebuch")).TotalCount);
    }

    [Fact]
    public async Task DeletedDemoAccount_LocksNobodyOut()
    {
        using var visitor = Visitor();
        using var other = Visitor();

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.DeleteAsync($"{Api}/account", Ct)).StatusCode);

        Assert.Equal(7, (await GetAsync<PagedResult<BookDto>>(other, "books")).TotalCount);
        Assert.Equal(0, (await GetAsync<PagedResult<BookDto>>(visitor, "books")).TotalCount);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1; DROP TABLE Users")]
    public async Task InvalidNumber_IsRefused(string id)
    {
        using var visitor = Visitor(id);

        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.GetAsync($"{Api}/books", Ct)).StatusCode);
    }

    [Fact]
    public async Task ParallelRequests_Work()
    {
        using var visitor = Visitor();

        var answers = await Task.WhenAll(Enumerable.Range(0, 40).Select(i => i % 4 == 0
            ? visitor.PostAsJsonAsync($"{Api}/books", new AddBookManuallyRequest { Title = $"Buch {i}" }, Ct)
            : visitor.GetAsync($"{Api}/{(i % 4 == 1 ? "books" : i % 4 == 2 ? "stats" : "profile")}", Ct)));

        Assert.All(answers, a => Assert.True(a.IsSuccessStatusCode, a.StatusCode.ToString()));
    }

    [Fact]
    public void Number_IsLimited()
    {
        var libraries = Factory.Services.GetRequiredService<DemoLibraries>();
        var first = Guid.NewGuid();
        var options = libraries.Open(first);

        for (var i = 0; i < DemoLibraries.MaxCount; i++)
            libraries.Open(Guid.NewGuid());

        Assert.Equal(DemoLibraries.MaxCount, libraries.Count);
        Assert.NotSame(options, libraries.Open(first));
    }

    [Fact]
    public void Size_IsLimited()
    {
        using var db = new DemoDbContext(Factory.Services.GetRequiredService<DemoLibraries>().Open(Guid.NewGuid()));
        var cover = db.CoverImages.First();
        cover.Content = new byte[8 * 1024 * 1024];

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }
}
