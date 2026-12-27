using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;

namespace Bookly.Api.Integration.Tests;

public sealed class LibraryIntegrationTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Books = "/api/library/books";

    private async Task<BookDto> AddAsync(AddBookManuallyRequest request)
    {
        var response = await Client.PostAsJsonAsync(Books, request, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookDto>(Ct))!;
    }

    private async Task<PagedResult<BookDto>> ListAsync(string query = "") =>
        (await Client.GetFromJsonAsync<PagedResult<BookDto>>(Books + query, Ct))!;

    [Fact]
    public async Task List_EmptyLibrary_ReturnsEmptyPage()
    {
        var page = await ListAsync();

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task List_SearchesFiltersSortsAndPages()
    {
        await AddAsync(new() { Title = "Momo", Authors = ["Michael Ende"], Status = ReadingStatus.Finished, Rating = 5 });
        await AddAsync(new() { Title = "Die unendliche Geschichte", Authors = ["Michael Ende"], Status = ReadingStatus.Finished, Rating = 4 });
        await AddAsync(new() { Title = "Schachnovelle", Authors = ["Stefan Zweig"], LentTo = "Anna" });

        Assert.Equal(2, (await ListAsync("?search=ende&status=Finished")).TotalCount);
        Assert.Equal("Schachnovelle", Assert.Single((await ListAsync("?lentOnly=true")).Items).Title);
        Assert.Equal("Momo", (await ListAsync("?sort=Rating&take=1")).Items[0].Title);

        foreach (var sort in Enum.GetValues<BookSort>())
            Assert.Equal(3, (await ListAsync($"?sort={sort}")).Items.Count);

        var second = await ListAsync("?sort=Title&skip=1&take=1");
        Assert.Equal("Momo", Assert.Single(second.Items).Title);
        Assert.Equal(3, second.TotalCount);
    }

    [Fact]
    public async Task Add_Update_Delete()
    {
        var book = await AddAsync(new() { Title = "Ohne ISBN", Authors = ["Oma", "Opa"] });
        Assert.Null(book.NormalizedIsbn);

        var update = await Client.PutAsJsonAsync(
            $"{Books}/{book.Id}",
            BookInput.From(book) with { Title = "Neu", Authors = ["Oma"], Status = ReadingStatus.Reading, Rating = 3 },
            Ct);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var stored = (await Client.GetFromJsonAsync<BookDto>($"{Books}/{book.Id}", Ct))!;
        Assert.Equal("Neu", stored.Title);
        Assert.Equal(["Oma"], stored.Authors);
        Assert.Equal(ReadingStatus.Reading, stored.Status);
        Assert.NotNull(stored.StartedOn);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{Books}/{book.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"{Books}/{book.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{Books}/{book.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Add_InvalidOrDuplicate_ReturnsProblemDetails()
    {
        var invalid = await Client.PostAsJsonAsync(Books, new AddBookManuallyRequest { Title = "", Rating = 9 }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);

        await AddAsync(new() { Title = "A", Isbn = "9780306406157" });
        var duplicate = await Client.PostAsJsonAsync(Books, new AddBookManuallyRequest { Title = "B", Isbn = "0306406152" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Stats_AreCalculatedByTheDatabase()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        await AddAsync(new() { Title = "A", Authors = ["Ende"], Status = ReadingStatus.Finished, FinishedOn = today, PageCount = 200, Rating = 4 });
        await AddAsync(new() { Title = "B", Status = ReadingStatus.Wishlist });

        var stats = (await Client.GetFromJsonAsync<LibraryStatsDto>("/api/library/stats", Ct))!;

        Assert.Equal(1, stats.OwnedBooks);
        Assert.Equal(1, stats.Wishlist);
        Assert.Equal(200, stats.PagesReadThisYear);
        Assert.Equal(4, stats.AverageRating);
        Assert.Equal(1, stats.FinishedPerMonth[^1].Count);
        Assert.Equal([new AuthorCount("Ende", 1)], stats.TopAuthors);
    }

    [Fact]
    public async Task ExportAndImport_RestoreTheLibrary()
    {
        await AddAsync(new() { Title = "Momo", Isbn = "9780306406157", Authors = ["Michael Ende"], Rating = 5 });
        await AddAsync(new() { Title = "Ohne ISBN", Authors = ["Oma"], Notes = "Dachboden" });
        var export = (await Client.GetFromJsonAsync<LibraryExport>("/api/library/export", Ct))!;
        await Factory.ClearDatabaseAsync();

        var first = await ImportAsync(export);
        var second = await ImportAsync(export);

        Assert.Equal(new ImportResult(2, 0, 0), first);
        Assert.Equal(new ImportResult(0, 2, 0), second);
        Assert.Equal("Dachboden", Assert.Single((await ListAsync("?search=ohne")).Items).Notes);

        async Task<ImportResult?> ImportAsync(LibraryExport file)
        {
            var response = await Client.PostAsJsonAsync("/api/library/import", file, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<ImportResult>(Ct);
        }
    }
}
