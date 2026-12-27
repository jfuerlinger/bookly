using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Services;
using Bookly.Core.UseCases;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.Tests.Fixtures;

/// <summary>Use cases on an in-memory database; "today" is always 15 June 2026.</summary>
public abstract class LibraryTestBase : IAsyncLifetime
{
    protected static readonly DateOnly Today = new(2026, 6, 15);

    protected BooklyDbContext Db { get; } = new(
        new DbContextOptionsBuilder<BooklyDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    protected TimeProvider Time { get; } = new FixedTime(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    protected CurrentUser User { get; } = TestData.SignedIn(1);

    protected BookRepository Books => new(Db, User);
    protected AuthorRepository Authors => new(Db, User);

    protected AddBookManuallyUseCase AddManually => new(Books, Authors, Db, new LibraryLimit(Db, User), Time);

    protected async Task<BookDto> AddAsync(AddBookManuallyRequest request)
    {
        var result = await AddManually.ExecuteAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(UseCaseOutcome.Success, result.Outcome);
        return result.Value!;
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
