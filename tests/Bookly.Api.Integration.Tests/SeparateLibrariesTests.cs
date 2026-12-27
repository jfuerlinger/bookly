using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;

namespace Bookly.Api.Integration.Tests;

/// <summary>What belongs to one user does not exist for another.</summary>
public sealed class SeparateLibrariesTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Isbn = "9780306406157";

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    [Fact]
    public async Task ForeignBooks_CannotBeSeenChangedOrDeleted()
    {
        using var anna = CreateClientFor("anna@example.com");
        using var bert = CreateClientFor("bert@example.com");
        var export = new LibraryExport
        {
            Books = [new() { Title = "Momo", Authors = ["Ende"], MetadataSource = "test", LentTo = "X", CoverLargeUrl = "https://covers.example.com/1.jpg" }],
        };
        await ReadAsync<ImportResult>(await anna.PostAsJsonAsync("/api/library/import", export, Ct));
        var book = Assert.Single((await anna.GetFromJsonAsync<PagedResult<BookDto>>("/api/library/books", Ct))!.Items);
        var author = Assert.Single((await anna.GetFromJsonAsync<PagedResult<AuthorDto>>("/api/library/authors", Ct))!.Items);

        Assert.Empty((await bert.GetFromJsonAsync<PagedResult<BookDto>>("/api/library/books", Ct))!.Items);
        Assert.Empty((await bert.GetFromJsonAsync<PagedResult<AuthorDto>>("/api/library/authors", Ct))!.Items);
        Assert.Empty((await bert.GetFromJsonAsync<LibraryExport>("/api/library/export", Ct))!.Books);
        var stats = (await bert.GetFromJsonAsync<LibraryStatsDto>("/api/library/stats", Ct))!;
        Assert.Equal((0, 0, 0), (stats.OwnedBooks, stats.Lent, stats.TopAuthors.Count));

        var input = BookInput.From(book) with { Title = "Meins" };
        HttpResponseMessage[] attempts =
        [
            await bert.GetAsync($"/api/library/books/{book.Id}", Ct),
            await bert.GetAsync($"/api/library/books/{book.Id}/cover", Ct),
            await bert.PutAsJsonAsync($"/api/library/books/{book.Id}", input, Ct),
            await bert.DeleteAsync($"/api/library/books/{book.Id}", Ct),
            await bert.GetAsync($"/api/library/authors/{author.Id}", Ct),
            await bert.PutAsJsonAsync($"/api/library/authors/{author.Id}", new AuthorInput { Name = "Neu" }, Ct),
            await bert.DeleteAsync($"/api/library/authors/{author.Id}", Ct),
        ];
        Assert.All(attempts, a => Assert.Equal(HttpStatusCode.NotFound, a.StatusCode));

        Assert.Equal(HttpStatusCode.OK, (await anna.GetAsync($"/api/library/books/{book.Id}/cover", Ct)).StatusCode);
        var unchanged = (await anna.GetFromJsonAsync<BookDto>($"/api/library/books/{book.Id}", Ct))!;
        Assert.Equal(("Momo", "Ende"), (unchanged.Title, Assert.Single(unchanged.Authors)));
    }

    [Fact]
    public async Task SameBook_CanStandInTwoLibraries()
    {
        using var anna = CreateClientFor("anna@example.com");
        using var bert = CreateClientFor("Bert@Example.com");
        using var bertAgain = CreateClientFor("bert@example.com");

        var first = await anna.PostAsJsonAsync("/api/library/isbn-scan", new IsbnScanRequest { Isbn = Isbn }, Ct);
        var second = await bert.PostAsJsonAsync("/api/library/isbn-scan", new IsbnScanRequest { Isbn = Isbn }, Ct);
        var again = await bertAgain.PostAsJsonAsync("/api/library/isbn-scan", new IsbnScanRequest { Isbn = Isbn }, Ct);

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.OK],
            new[] { first.StatusCode, second.StatusCode, again.StatusCode });
        Assert.NotEqual((await ReadAsync<BookDto>(first)).Id, (await ReadAsync<BookDto>(second)).Id);
    }

    [Fact]
    public async Task FirstRequestsAtOnce_CreateOneUser()
    {
        var clients = Enumerable.Range(0, 8).Select(_ => CreateClientFor("new@example.com")).ToList();

        var responses = await Task.WhenAll(clients.Select(c => c.GetAsync("/api/library/stats", Ct)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var (scope, db) = Factory.CreateDbScope();
        using (scope)
            Assert.Single(db.Users, u => u.Email == "new@example.com");
        clients.ForEach(c => c.Dispose());
    }
}
