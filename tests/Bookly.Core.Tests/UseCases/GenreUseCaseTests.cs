using Bookly.Contracts;
using Bookly.Core.Entities;
using Bookly.Core.Models;
using Bookly.Core.Services;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Core.Tests.UseCases;

public class GenreUseCaseTests : LibraryTestBase
{
    private const string Isbn = "9783161484100";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private FillMissingGenresUseCase Fill(Func<BookMetadata?> answer) =>
        new(new GenreLookup([new Catalog(answer)], NullLogger<GenreLookup>.Instance), Db, Time);

    private static BookMetadata Found(params Genre[] genres) => new() { Title = "Momo", Source = "test", Genres = [.. genres] };

    private Task<Book> StoredAsync() => Db.Books.AsNoTracking().SingleAsync(Ct);

    [Fact]
    public async Task MissingGenres_AreFilledOnce()
    {
        await AddAsync(new() { Title = "Momo", Isbn = Isbn });

        Assert.Equal(1, await Fill(() => Found(Genre.Fantasy)).ExecuteAsync(Ct));
        Assert.Equal([Genre.Fantasy], (await StoredAsync()).Genres);
        Assert.Equal(0, await Fill(() => throw new InvalidOperationException()).ExecuteAsync(Ct));
        Assert.Null((await StoredAsync()).GenresRetryAtUtc);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 90)]
    public async Task WithoutAnswer_TheCatalogsAreAskedAgainLater(bool fails, int days)
    {
        await AddAsync(new() { Title = "Momo", Isbn = Isbn });

        Assert.Equal(0, await Fill(() => fails ? throw new HttpRequestException() : Found()).ExecuteAsync(Ct));

        Assert.Equal(Time.GetUtcNow().UtcDateTime.AddDays(days), (await StoredAsync()).GenresRetryAtUtc);
        Assert.Equal(0, await Fill(() => Found(Genre.Fantasy)).ExecuteAsync(Ct));
    }

    [Fact]
    public async Task GenresRemovedByTheUser_DoNotComeBack()
    {
        var book = await AddAsync(new() { Title = "Momo", Isbn = Isbn, Genres = [Genre.Crime] });
        var update = new UpdateBookUseCase(Books, Authors, Db, Time);

        // Older apps do not send the field
        await update.ExecuteAsync(book.Id, new() { Title = "Momo" }, Ct);
        Assert.Equal([Genre.Crime], (await StoredAsync()).Genres);

        await update.ExecuteAsync(book.Id, new() { Title = "Momo", Genres = [] }, Ct);
        Db.ChangeTracker.Clear();
        Assert.Equal(0, await Fill(() => Found(Genre.Fantasy)).ExecuteAsync(Ct));
        Assert.Empty((await StoredAsync()).Genres);
    }

    [Fact]
    public async Task TooManyOrUnknownGenres_AreRejected()
    {
        foreach (var genres in new List<Genre>[] { [.. Enum.GetValues<Genre>().Take(Genres.MaxPerBook + 1)], [(Genre)99] })
        {
            var result = await AddManually.ExecuteAsync(new() { Title = "Momo", Genres = genres }, Ct);
            Assert.Contains("genres", result.Errors.Keys);
        }
    }

    private sealed class Catalog(Func<BookMetadata?> answer) : IBookMetadataProvider
    {
        public string SourceName => "test";
        public Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default) => Task.FromResult(answer());
    }
}
