using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Api.Integration.Tests;

/// <summary>From the own stars to books of the neighbours.</summary>
public sealed class RecommendationTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Api = "/api/library";

    [Fact]
    public async Task Rating_ChangesOnlyTheStars_OfOwnBooks()
    {
        using var anna = await JoinAsync("Anna");
        using var bert = await JoinAsync("Bert");
        var book = await AddAsync(anna, new() { Title = "Momo", Status = ReadingStatus.Finished, Notes = "schön", Genres = [Genre.Fantasy] });
        Assert.Equal(1, (await GetAsync<TasteDto>(anna, "taste")).UnratedBooks);
        Assert.Equal("Momo", Assert.Single((await GetAsync<PagedResult<BookDto>>(anna, "books?unratedOnly=true")).Items).Title);

        var rated = await ReadAsync<BookDto>(await RateAsync(anna, book.Id, 5));

        Assert.Equal((5, "schön", ReadingStatus.Finished), (rated.Rating, rated.Notes, rated.Status));
        Assert.Empty((await GetAsync<PagedResult<BookDto>>(anna, "books?unratedOnly=true")).Items);
        var taste = await GetAsync<TasteDto>(anna, "taste");
        Assert.Equal((1, 0), (taste.RatedBooks, taste.UnratedBooks));
        Assert.Equal(new GenreTaste(Genre.Fantasy, 1, 5), Assert.Single(taste.Genres));

        Assert.Equal(HttpStatusCode.BadRequest, (await RateAsync(anna, book.Id, 6)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RateAsync(bert, book.Id, 1)).StatusCode);
        Assert.Equal(0, (await GetAsync<TasteDto>(bert, "taste")).RatedBooks);
        Assert.Null((await ReadAsync<BookDto>(await RateAsync(anna, book.Id, null))).Rating);
    }

    [Fact]
    public async Task Recommendations_FitTheTaste_AndLeaveOutWhatIKnow()
    {
        using var me = await JoinAsync("Ich", 48.23, 14.1);
        await AddAsync(me, new() { Title = "Der Hobbit", Authors = ["J. R. R. Tolkien"], Genres = [Genre.Fantasy], Rating = 5 });
        await AddAsync(me, new() { Title = "Kitsch", Authors = ["X"], Genres = [Genre.Romance], Rating = 1 });
        await AddAsync(me, new() { Title = "Dune", Authors = ["Frank Herbert"], Status = ReadingStatus.Wishlist });

        using var near = await JoinAsync("Nah", 48.25, 14.1);
        using var far = await JoinAsync("Fern", 48.35, 14.1);
        await OfferAsync(near, new() { Title = "Der  Hobbit", Authors = ["J.R.R. Tolkien"], Genres = [Genre.Fantasy] });
        await OfferAsync(near, new() { Title = "Momo", Authors = ["Michael Ende"], Genres = [Genre.Fantasy], Rating = 1 });
        await OfferAsync(near, new() { Title = "Noch mehr Kitsch", Authors = ["Y"], Genres = [Genre.Romance] });
        await OfferAsync(near, new() { Title = "Ohne Genre", Authors = ["Z"] });
        await AddAsync(near, new() { Title = "Privat", Authors = ["J. R. R. Tolkien"], Genres = [Genre.Fantasy] });
        await OfferAsync(far, new() { Title = "Momo", Authors = ["Michael Ende"], Genres = [Genre.Fantasy] });
        await OfferAsync(far, new() { Title = "Das Silmarillion", Authors = ["J.R.R. Tolkien"], Genres = [Genre.Fantasy] });
        await OfferAsync(far, new() { Title = "Dune", Authors = ["Frank Herbert"], Genres = [Genre.ScienceFiction] });

        var found = await GetAsync<PagedResult<RecommendationDto>>(me, "recommendations");

        Assert.Equal(
            [
                ("Dune", "Fern", "Steht auf deiner Merkliste"),
                ("Das Silmarillion", "Fern", "Auch von J. R. R. Tolkien, wie „Der Hobbit“"),
                ("Momo", "Nah", "Fantasy, wie „Der Hobbit“"),
            ],
            found.Items.Select(r => (r.Book.Title, r.Book.OwnerName, r.Reason)));
        Assert.Equal(3, found.TotalCount);
        Assert.Equal([Genre.Fantasy], found.Items[1].Book.Genres);

        var second = await GetAsync<PagedResult<RecommendationDto>>(me, "recommendations?skip=1&take=1");
        Assert.Equal(("Das Silmarillion", 3), (Assert.Single(second.Items).Book.Title, second.TotalCount));
        Assert.Equal("Momo", Assert.Single((await GetAsync<PagedResult<RecommendationDto>>(me, "recommendations?radiusKm=5")).Items).Book.Title);

        // Neither the ratings of others nor their private books show anywhere
        var answer = await me.GetStringAsync($"{Api}/recommendations", Ct);
        Assert.DoesNotContain("rating", answer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Privat", answer, StringComparison.Ordinal);

        await me.PutAsync($"{Api}/blocks/{found.Items[0].Book.OwnerId}", null, Ct);
        Assert.Equal("Nah", Assert.Single((await GetAsync<PagedResult<RecommendationDto>>(me, "recommendations")).Items).Book.OwnerName);
    }

    [Fact]
    public async Task WithoutLocation_ThereIsAHint()
    {
        using var me = await JoinAsync("Ich");

        Assert.Equal(HttpStatusCode.BadRequest, (await me.GetAsync($"{Api}/recommendations", Ct)).StatusCode);
    }

    [Fact]
    public async Task Genres_AreStored_AndMissingOnesFoundByTheQuery()
    {
        using var me = await JoinAsync("Ich");
        var chosen = await AddAsync(me, new() { Title = "Momo", Isbn = "9783161484100", Genres = [Genre.Fantasy, Genre.Children] });
        Assert.Equal([Genre.Fantasy, Genre.Children], (await GetAsync<BookDto>(me, $"books/{chosen.Id}")).Genres);
        await ReadAsync<BookDto>(await me.PutAsJsonAsync($"{Api}/books/{chosen.Id}", new { title = "Momo", genres = Array.Empty<string>() }, Ct));
        var missing = await AddAsync(me, new() { Title = "Jim Knopf", Isbn = "9783150099001" });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IFillMissingGenresUseCase>().ExecuteAsync(Ct);

        // The catalog of the tests knows no genres; what matters is which books it was asked for
        var books = await scope.ServiceProvider.GetRequiredService<BooklyDbContext>().Books.AsNoTracking().ToDictionaryAsync(b => b.Id, Ct);
        Assert.Equal(Bookly.Core.Entities.Book.Never, books[chosen.Id].GenresRetryAtUtc);
        Assert.InRange(books[missing.Id].GenresRetryAtUtc!.Value, DateTime.UtcNow, DateTime.UtcNow.AddDays(91));
    }

    private static Task<HttpResponseMessage> RateAsync(HttpClient client, int id, int? rating) =>
        client.PutAsJsonAsync($"{Api}/books/{id}/rating", new { rating }, Ct);

    private static async Task<BookDto> AddAsync(HttpClient client, AddBookManuallyRequest book) =>
        await ReadAsync<BookDto>(await client.PostAsJsonAsync($"{Api}/books", book, Ct));

    private static Task<BookDto> OfferAsync(HttpClient client, AddBookManuallyRequest book) =>
        AddAsync(client, book with { IsPublished = true });

    private async Task<HttpClient> JoinAsync(string name, double? latitude = null, double? longitude = null)
    {
        var client = CreateClientFor($"{name}@example.com");
        await ReadAsync<ProfileDto>(await client.PutAsJsonAsync($"{Api}/profile", new { name }, Ct));
        if (latitude is not null)
            await ReadAsync<ProfileDto>(await client.PutAsJsonAsync($"{Api}/profile/location", new { latitude, longitude }, Ct));
        return client;
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string url) =>
        await ReadAsync<T>(await client.GetAsync($"{Api}/{url}", Ct));

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }
}
