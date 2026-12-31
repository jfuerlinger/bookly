using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;

namespace Bookly.Api.Integration.Tests;

/// <summary>What users see of each other, and what a block takes away again.</summary>
public sealed class CommunityTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Api = "/api/library";

    [Fact]
    public async Task PublishedBook_IsFoundNearby_WithoutAnythingPrivate()
    {
        using var anna = await JoinAsync("Anna", 48.234, 14.106);
        using var bert = await JoinAsync("Bert", 48.306, 14.286);
        var book = await AddBookAsync(anna, new()
        {
            Title = "Momo", Authors = ["Ende"], MetadataSource = "test",
            LentTo = "Carla", Notes = "geheim", Rating = 2, CoverLargeUrl = "https://covers.example.com/1.jpg",
        });
        Assert.False(book.IsPublished);
        Assert.Empty((await NearbyAsync(bert)).Items);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(bert, $"shared/{book.Id}"));

        await PublishAsync(anna, book);

        var found = Assert.Single((await NearbyAsync(bert, "search=mom")).Items);
        Assert.Equal((book.Id, "Anna", true, 16), (found.Id, found.OwnerName, found.IsLent, found.DistanceKm));
        Assert.Empty((await NearbyAsync(bert, "radiusKm=10")).Items);
        Assert.Empty((await NearbyAsync(anna)).Items);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(bert, $"books/{book.Id}/cover"));
        // Only the cover is shared, not the book's own address
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(bert, $"books/{book.Id}"));

        foreach (var url in new[] { "nearby", $"shared/{book.Id}", $"people/{found.OwnerId}/books", $"people/{found.OwnerId}" })
        {
            var answer = await bert.GetStringAsync($"{Api}/{url}", Ct);
            Assert.All(["Carla", "geheim", "rating", "example.com", "latitude", "48.23"],
                secret => Assert.DoesNotContain(secret, answer, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task PrivateBook_AndWishList_AreInvisible()
    {
        using var anna = await JoinAsync("Anna", 48.23, 14.1);
        using var bert = await JoinAsync("Bert", 48.23, 14.1);
        var wish = await AddBookAsync(anna, new() { Title = "Wunsch", MetadataSource = "test", Status = ReadingStatus.Wishlist });
        var owned = await AddBookAsync(anna, new() { Title = "Regal", MetadataSource = "test" });

        var published = await ReadAsync<VisibilityResult>(
            await anna.PutAsJsonAsync($"{Api}/books/visibility", new { isPublished = true }, Ct));
        Assert.Equal(2, published.Changed);
        Assert.Equal("Regal", Assert.Single((await NearbyAsync(bert)).Items).Title);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(bert, $"shared/{wish.Id}"));

        // Older apps do not know the field and must not change it
        await ReadAsync<BookDto>(await anna.PutAsJsonAsync($"{Api}/books/{owned.Id}", new { title = "Regal 2" }, Ct));
        Assert.Equal("Regal 2", Assert.Single((await NearbyAsync(bert)).Items).Title);

        await ReadAsync<VisibilityResult>(await anna.PutAsJsonAsync($"{Api}/books/visibility", new { isPublished = false }, Ct));
        Assert.Empty((await NearbyAsync(bert)).Items);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(bert, $"books/{owned.Id}/cover"));
    }

    [Fact]
    public async Task ImportedBooks_ArePrivate()
    {
        using var anna = await JoinAsync("Anna");

        Assert.False((await AddBookAsync(anna, new() { Title = "Momo", MetadataSource = "test", IsPublished = true })).IsPublished);
    }

    [Fact]
    public async Task NearestBooks_ComeFirst()
    {
        using var me = await JoinAsync("Ich", 48.23, 14.1);
        foreach (var (name, latitude) in new[] { ("Weit", 48.43), ("Nah", 48.25), ("Mittel", 48.33) })
        {
            using var other = await JoinAsync(name, latitude, 14.1);
            await PublishAsync(other, await AddBookAsync(other, new() { Title = name, MetadataSource = "test" }));
        }

        Assert.Equal(["Nah", "Mittel", "Weit"], (await NearbyAsync(me)).Items.Select(b => b.Title));
        var second = await NearbyAsync(me, "skip=1&take=1");
        Assert.Equal(("Mittel", 3), (Assert.Single(second.Items).Title, second.TotalCount));
    }

    [Fact]
    public async Task Friendship_NeedsBothSides()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));

        Assert.Equal(Relationship.RequestSent, (await PutAsync<PersonDto>(anna, $"friends/{bertId}")).Relationship);
        Assert.Equal(Relationship.RequestSent, (await PutAsync<PersonDto>(anna, $"friends/{bertId}")).Relationship);
        Assert.Equal(1, (await GetAsync<ProfileDto>(bert, "profile")).FriendRequests);
        Assert.Equal(Relationship.RequestReceived, Assert.Single(await GetAsync<List<PersonDto>>(bert, "friends")).Relationship);

        Assert.Equal(Relationship.Friend, (await PutAsync<PersonDto>(bert, $"friends/{annaId}")).Relationship);
        Assert.Equal(Relationship.Friend, (await GetAsync<PersonDto>(anna, $"people/{bertId}")).Relationship);

        Assert.Equal(HttpStatusCode.NoContent, (await anna.DeleteAsync($"{Api}/friends/{bertId}", Ct)).StatusCode);
        Assert.Empty(await GetAsync<List<PersonDto>>(bert, "friends"));
        Assert.Equal(HttpStatusCode.NotFound, (await anna.DeleteAsync($"{Api}/friends/{bertId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.PutAsync($"{Api}/friends/{annaId}", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Chat_ReachesOnlyTheTwoPeople()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        using var carla = await JoinAsync("Carla");
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));

        await SendAsync(anna, bertId, "Hallo Bert");
        await SendAsync(anna, bertId, "Noch da?");
        await SendAsync(bert, annaId, "Ja!");

        var chat = Assert.Single(await GetAsync<List<ConversationDto>>(bert, "chats"));
        Assert.Equal((annaId, "Anna", 2, "Ja!", true),
            (chat.PersonId, chat.PersonName, chat.UnreadCount, chat.LastMessage.Text, chat.LastMessage.FromMe));
        Assert.Equal(["Ja!", "Noch da?", "Hallo Bert"],
            (await GetAsync<PagedResult<MessageDto>>(bert, $"chats/{annaId}")).Items.Select(m => m.Text));
        Assert.Equal(2, (await GetAsync<ProfileDto>(bert, "profile")).UnreadMessages);

        Assert.Equal(2, (await PutAsync<MarkedAsRead>(bert, $"chats/{annaId}/read")).Count);
        Assert.Equal(0, (await GetAsync<ProfileDto>(bert, "profile")).UnreadMessages);
        Assert.Equal(1, (await GetAsync<ProfileDto>(anna, "profile")).UnreadMessages);
        Assert.NotNull((await GetAsync<PagedResult<MessageDto>>(anna, $"chats/{bertId}")).Items[^1].ReadAtUtc);

        Assert.Empty(await GetAsync<List<ConversationDto>>(carla, "chats"));
        Assert.Empty((await GetAsync<PagedResult<MessageDto>>(carla, $"chats/{annaId}")).Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Block_HidesBothFromEachOther(bool annaBlocks)
    {
        using var anna = await JoinAsync("Anna", 48.23, 14.1);
        using var bert = await JoinAsync("Bert", 48.23, 14.1);
        var (annaId, bertId) = (await IdAsync(anna), await IdAsync(bert));
        var book = await AddBookAsync(anna, new() { Title = "Momo", MetadataSource = "test", CoverLargeUrl = "https://covers.example.com/1.jpg" });
        await PublishAsync(anna, book);
        await PutAsync<PersonDto>(anna, $"friends/{bertId}");
        await PutAsync<PersonDto>(bert, $"friends/{annaId}");
        await SendAsync(bert, annaId, "Hallo");
        var (blocker, blockedId) = annaBlocks ? (anna, bertId) : (bert, annaId);

        await PutAsync<BlockedPersonDto>(blocker, $"blocks/{blockedId}");
        await PutAsync<BlockedPersonDto>(blocker, $"blocks/{blockedId}");

        Assert.Empty((await NearbyAsync(bert)).Items);
        foreach (var url in new[] { $"shared/{book.Id}", $"books/{book.Id}/cover", $"people/{annaId}", $"people/{annaId}/books", $"chats/{annaId}" })
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(bert, url));
        foreach (var (client, other) in new[] { (anna, bertId), (bert, annaId) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"{Api}/chats/{other}", new { text = "Hallo?" }, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync($"{Api}/friends/{other}", null, Ct)).StatusCode);
            Assert.Empty(await GetAsync<List<ConversationDto>>(client, "chats"));
            Assert.Empty(await GetAsync<List<PersonDto>>(client, "friends"));
            Assert.Equal(0, (await GetAsync<ProfileDto>(client, "profile")).UnreadMessages);
        }
        Assert.Empty((await GetAsync<PagedResult<PersonDto>>(bert, "people?search=anna")).Items);

        // Only the one who blocked knows about it and can undo it
        var (blocked, blockerId) = annaBlocks ? (bert, annaId) : (anna, bertId);
        Assert.Empty(await GetAsync<List<BlockedPersonDto>>(blocked, "blocks"));
        Assert.Equal(HttpStatusCode.NotFound, (await blocked.PutAsync($"{Api}/blocks/{blockerId}", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await blocked.DeleteAsync($"{Api}/blocks/{blockerId}", Ct)).StatusCode);
        Assert.Equal(blockedId, Assert.Single(await GetAsync<List<BlockedPersonDto>>(blocker, "blocks")).Id);

        Assert.Equal(HttpStatusCode.NoContent, (await blocker.DeleteAsync($"{Api}/blocks/{blockedId}", Ct)).StatusCode);
        Assert.Single((await NearbyAsync(bert)).Items);
        Assert.Empty(await GetAsync<List<PersonDto>>(anna, "friends"));
    }

    [Fact]
    public async Task WithoutName_NobodyFindsYou_AndYouContactNobody()
    {
        using var anna = await JoinAsync("Anna", 48.23, 14.1);
        using var nameless = CreateClientFor("nameless@example.com");
        await ReadAsync<ProfileDto>(await nameless.PutAsJsonAsync($"{Api}/profile/location", new { latitude = 48.23, longitude = 14.1 }, Ct));
        await PublishAsync(nameless, await AddBookAsync(nameless, new() { Title = "Momo", MetadataSource = "test" }));
        var annaId = await IdAsync(anna);

        Assert.Empty((await NearbyAsync(anna)).Items);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(anna, $"people/{await IdAsync(nameless)}"));
        Assert.Equal(HttpStatusCode.Conflict, (await nameless.PutAsync($"{Api}/friends/{annaId}", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await nameless.PostAsJsonAsync($"{Api}/chats/{annaId}", new { text = "Hallo" }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Name_IsUnique_AndNeverAnEmailAddress()
    {
        using var anna = await JoinAsync("Anna Berg");
        using var bert = await JoinAsync("Bert");

        Assert.Equal(HttpStatusCode.Conflict, await RenameAsync(bert, "ANNA  berg"));
        Assert.Equal(HttpStatusCode.BadRequest, await RenameAsync(bert, "bert@example.com"));
        Assert.Equal(HttpStatusCode.BadRequest, await RenameAsync(bert, "B"));
        Assert.Equal(HttpStatusCode.OK, await RenameAsync(anna, "Anna BERG"));
        Assert.Equal(HttpStatusCode.OK, await RenameAsync(bert, " "));
        Assert.Null((await GetAsync<ProfileDto>(bert, "profile")).Name);
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(bert, "people?search=a"));
    }

    [Fact]
    public async Task WelcomeTour_IsShownToANewUser_UntilSeen()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        Assert.True((await GetAsync<ProfileDto>(anna, "profile")).ShowWelcomeTour);

        var seen = await ReadAsync<ProfileDto>(await anna.PutAsJsonAsync($"{Api}/profile/welcome-tour", new { show = false }, Ct));

        Assert.False(seen.ShowWelcomeTour);
        Assert.False((await GetAsync<ProfileDto>(anna, "profile")).ShowWelcomeTour);
        Assert.True((await GetAsync<ProfileDto>(bert, "profile")).ShowWelcomeTour);
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PutAsJsonAsync($"{Api}/profile/welcome-tour", new { }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Location_IsRounded_AndCanBeDeleted()
    {
        using var anna = await JoinAsync("Anna", 48.23456, 14.10987);

        Assert.Equal(new LocationDto(null, 48.23, 14.11), (await GetAsync<ProfileDto>(anna, "profile")).Location);
        var (scope, db) = Factory.CreateDbScope();
        using (scope)
            Assert.Equal(48.23, Assert.Single(db.Users, u => u.Name == "Anna").Latitude);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PutAsJsonAsync($"{Api}/profile/location", new { latitude = 91, longitude = 14 }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PutAsJsonAsync($"{Api}/profile/location", new { latitude = 48 }, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await anna.DeleteAsync($"{Api}/profile/location", Ct)).StatusCode);
        Assert.Null((await GetAsync<ProfileDto>(anna, "profile")).Location);
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(anna, "nearby"));
    }

    [Fact]
    public async Task AbusiveWords_ReachNobody()
    {
        using var anna = await JoinAsync("Anna", 48.23, 14.1);
        using var bert = await JoinAsync("Bert", 48.23, 14.1);
        var bad = await AddBookAsync(anna, new() { Title = "Du Arschloch", MetadataSource = "test" });
        await AddBookAsync(anna, new() { Title = "Momo", MetadataSource = "test" });

        Assert.Equal(HttpStatusCode.BadRequest, await RenameAsync(anna, "Arschloch"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PostAsJsonAsync($"{Api}/chats/{await IdAsync(bert)}", new { text = "Du Arschloch!" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PutAsJsonAsync($"{Api}/books/{bad.Id}", BookInput.From(bad) with { IsPublished = true }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PostAsJsonAsync($"{Api}/books", new { title = "Du Arschloch 2", isPublished = true }, Ct)).StatusCode);

        // Private books may be called anything
        await ReadAsync<BookDto>(await anna.PutAsJsonAsync($"{Api}/books/{bad.Id}", BookInput.From(bad) with { Notes = "x" }, Ct));
        Assert.Equal(1, (await ReadAsync<VisibilityResult>(
            await anna.PutAsJsonAsync($"{Api}/books/visibility", new { isPublished = true }, Ct))).Changed);
        Assert.Equal("Momo", Assert.Single((await NearbyAsync(bert)).Items).Title);
    }

    [Fact]
    public async Task Messages_AreLimited()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var bertId = await IdAsync(bert);

        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsJsonAsync($"{Api}/chats/{bertId}", new { text = " " }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anna.PostAsJsonAsync($"{Api}/chats/{bertId}", new { text = new string('x', 2001) }, Ct)).StatusCode);

        HttpStatusCode status;
        var sent = 0;
        do
        {
            status = (await anna.PostAsJsonAsync($"{Api}/chats/{bertId}", new { text = "Hallo" }, Ct)).StatusCode;
            sent++;
        } while (status == HttpStatusCode.OK && sent < 100);
        Assert.Equal(HttpStatusCode.Conflict, status);
    }

    private async Task<HttpClient> JoinAsync(string name, double? latitude = null, double? longitude = null)
    {
        var client = CreateClientFor($"{name.Replace(' ', '.')}@example.com");
        Assert.Equal(HttpStatusCode.OK, await RenameAsync(client, name));
        if (latitude is not null)
            await ReadAsync<ProfileDto>(await client.PutAsJsonAsync($"{Api}/profile/location", new { latitude, longitude }, Ct));
        return client;
    }

    private static async Task<HttpStatusCode> RenameAsync(HttpClient client, string name) =>
        (await client.PutAsJsonAsync($"{Api}/profile", new { name }, Ct)).StatusCode;

    private static async Task<int> IdAsync(HttpClient client) => (await GetAsync<ProfileDto>(client, "profile")).Id;

    private static async Task<BookDto> AddBookAsync(HttpClient client, BookDto book)
    {
        await ReadAsync<ImportResult>(await client.PostAsJsonAsync($"{Api}/import", new LibraryExport { Books = [book] }, Ct));
        return (await GetAsync<PagedResult<BookDto>>(client, "books")).Items.Single(b => b.Title == book.Title);
    }

    private static async Task PublishAsync(HttpClient client, BookDto book) => await ReadAsync<BookDto>(
        await client.PutAsJsonAsync($"{Api}/books/{book.Id}", BookInput.From(book) with { IsPublished = true }, Ct));

    private static async Task SendAsync(HttpClient client, int personId, string text) => await ReadAsync<MessageDto>(
        await client.PostAsJsonAsync($"{Api}/chats/{personId}", new MessageInput { Text = text }, Ct));

    private static Task<PagedResult<SharedBookDto>> NearbyAsync(HttpClient client, string query = "") =>
        GetAsync<PagedResult<SharedBookDto>>(client, $"nearby?{query}");

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string url) =>
        (await client.GetAsync($"{Api}/{url}", Ct)).StatusCode;

    private static async Task<T> GetAsync<T>(HttpClient client, string url) =>
        await ReadAsync<T>(await client.GetAsync($"{Api}/{url}", Ct));

    private static async Task<T> PutAsync<T>(HttpClient client, string url) =>
        await ReadAsync<T>(await client.PutAsync($"{Api}/{url}", null, Ct));

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }
}
