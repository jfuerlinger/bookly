using System.Net;
using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Contracts;
using Bookly.Core.Services;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bookly.Api.Integration.Tests;

public sealed class CoverIntegrationTests(PostgresContainer postgres) : ApiTestBase(postgres)
{
    private const string Books = "/api/library/books";

    private int Downloads => ((StubCoverDownloader)Factory.Services.GetRequiredService<ICoverDownloader>()).Downloads;

    [Fact]
    public async Task Cover_IsFetchedOnce_StoredAndDeletedWithTheBook()
    {
        var id = await AddBookAsync(withCover: true);

        var first = await Client.GetAsync($"{Books}/{id}/cover", Ct);
        var second = await Client.GetAsync($"{Books}/{id}/cover", Ct);

        Assert.Equal("image/jpeg", first.Content.Headers.ContentType?.MediaType);
        Assert.Equal(StubCoverDownloader.Image, await second.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal(1, Downloads);

        await Client.DeleteAsync($"{Books}/{id}", Ct);
        var (scope, db) = Factory.CreateDbScope();
        using (scope)
            Assert.False(await db.CoverImages.AnyAsync(Ct));
    }

    [Fact]
    public async Task ParallelRequests_AllGetTheCover()
    {
        var id = await AddBookAsync(withCover: true);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Client.GetAsync($"{Books}/{id}/cover", Ct)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task MissingCovers_AreFilledInTheBackground()
    {
        await AddBookAsync(withCover: true);
        var without = await AddBookAsync(withCover: false);

        await using var scope = Factory.Services.CreateAsyncScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IFillMissingCoversUseCase>().ExecuteAsync(Ct);

        Assert.Equal(1, loaded);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"{Books}/{without}/cover", Ct)).StatusCode);
    }

    private async Task<int> AddBookAsync(bool withCover)
    {
        var response = await Client.PostAsJsonAsync(Books, new AddBookManuallyRequest { Title = "Momo" }, Ct);
        var id = (await response.Content.ReadFromJsonAsync<BookDto>(Ct))!.Id;
        if (withCover)
        {
            var (scope, db) = Factory.CreateDbScope();
            using (scope)
            {
                await db.Books.Where(b => b.Id == id).ExecuteUpdateAsync(
                    s => s.SetProperty(b => b.CoverLargeUrl, "https://books.google.com/cover"), Ct);
            }
        }
        return id;
    }
}
