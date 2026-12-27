using Bookly.Contracts;
using Bookly.Core.Models;
using Bookly.Core.Services;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Core.Tests.UseCases;

public class CoverUseCaseTests : LibraryTestBase
{
    private const string Url = "https://books.google.com/cover";
    private readonly FakeSource _source = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LoadCoverUseCase LoadCover =>
        new(Books, new CoverLookup([_source], NullLogger<CoverLookup>.Instance), _source, Db, Time);

    [Fact]
    public async Task Load_FindsStoresAndThenServesFromTheDatabase()
    {
        var id = await AddBookAsync();

        var first = await LoadCover.ExecuteAsync(id, Ct);
        var second = await LoadCover.ExecuteAsync(id, Ct);

        Assert.Equal([1, 2, 3], first?.Content);
        Assert.Equal([1, 2, 3], second?.Content);
        Assert.Equal((1, 1), (_source.Searches, _source.Downloads));
        Assert.Equal(Url, (await Db.Books.SingleAsync(Ct)).CoverLargeUrl);
    }

    [Fact]
    public async Task Load_NewCoverAddress_ReplacesTheStoredImage()
    {
        var id = await AddBookAsync();
        await LoadCover.ExecuteAsync(id, Ct);
        (await Db.Books.SingleAsync(Ct)).CoverLargeUrl = $"{Url}/new";
        await Db.SaveChangesAsync(Ct);

        await LoadCover.ExecuteAsync(id, Ct);

        Assert.Equal(2, _source.Downloads);
        Assert.Equal($"{Url}/new", (await Db.CoverImages.SingleAsync(Ct)).SourceUrl);
    }

    [Theory]
    [InlineData(false, 7 * 24)] // no cover known
    [InlineData(true, 1)] // source did not answer
    public async Task Load_WithoutCover_WaitsBeforeAskingAgain(bool fails, int hours)
    {
        _source.Cover = null;
        _source.Fails = fails;
        var id = await AddBookAsync();

        Assert.Null(await LoadCover.ExecuteAsync(id, Ct));
        Assert.Null(await LoadCover.ExecuteAsync(id, Ct));

        Assert.Equal(1, _source.Searches);
        Assert.Equal(Time.GetUtcNow().UtcDateTime.AddHours(hours), (await Db.Books.SingleAsync(Ct)).CoverRetryAtUtc);
    }

    [Fact]
    public void CoverPath_ChangesWithTheCover()
    {
        var book = new BookDto { Id = 7, Title = "Momo", MetadataSource = "test" };

        Assert.Null(book.CoverPath);
        Assert.StartsWith("/covers/7?v=", (book with { CoverSmallUrl = Url }).CoverPath);
        Assert.NotEqual((book with { CoverSmallUrl = Url }).CoverPath, (book with { CoverLargeUrl = $"{Url}/new" }).CoverPath);
    }

    [Fact]
    public async Task Load_UnknownBook_ReturnsNull() => Assert.Null(await LoadCover.ExecuteAsync(42, Ct));

    [Fact]
    public async Task Fill_LoadsOnlyMissingCovers()
    {
        await AddBookAsync();
        var fill = new FillMissingCoversUseCase(LoadCover, Db, Time);

        Assert.Equal(1, await fill.ExecuteAsync(Ct));
        Assert.Equal(0, await fill.ExecuteAsync(Ct));
        Assert.Equal(1, _source.Downloads);
    }

    [Fact]
    public async Task Isbn_CatalogsWithoutCover_CoverSourceIsAsked()
    {
        var orchestrator = new BookLookupOrchestrator([new Catalog()], NullLogger<BookLookupOrchestrator>.Instance);
        var service = new IsbnMetadataService(orchestrator, new CoverLookup([_source], NullLogger<CoverLookup>.Instance));

        var metadata = await service.ResolveIsbnAsync(TestData.ValidIsbn13, Ct);

        Assert.Equal(Url, metadata?.CoverLargeUrl);
        Assert.Equal("Catalog", metadata?.Source);
    }

    private async Task<int> AddBookAsync() => (await AddAsync(new() { Title = "Momo", Isbn = TestData.ValidIsbn13 })).Id;

    private sealed class Catalog : IBookMetadataProvider
    {
        public string SourceName => "Catalog";
        public Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default) =>
            Task.FromResult<BookMetadata?>(new BookMetadata { Title = "Momo", Source = SourceName });
    }

    private sealed class FakeSource : ICoverFinder, ICoverDownloader
    {
        public BookCover? Cover { get; set; } = new(null, null, Url);
        public bool Fails { get; set; }
        public int Searches { get; private set; }
        public int Downloads { get; private set; }
        public string SourceName => "Fake";

        public Task<BookCover?> FindAsync(CoverQuery query, CancellationToken cancellationToken = default)
        {
            Searches++;
            return Fails ? throw new HttpRequestException("blocked") : Task.FromResult(Cover);
        }

        public Task<CoverFile?> DownloadAsync(string url, CancellationToken cancellationToken = default)
        {
            Downloads++;
            return Task.FromResult<CoverFile?>(new CoverFile([1, 2, 3], "image/jpeg"));
        }
    }
}
