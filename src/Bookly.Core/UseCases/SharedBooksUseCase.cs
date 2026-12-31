using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class SharedBooksUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, TimeProvider timeProvider) : ISharedBooksUseCase
{
    public async Task<VisibilityResult> PublishAllAsync(bool isPublished, CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var books = await dbContext.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => b.OwnerId == me && b.IsPublished != isPublished)
            .ToListAsync(cancellationToken);
        if (isPublished)
            books.RemoveAll(b => !BookInputValidator.IsPublishable(BookInput.From(b.ToDto())));
        var now = timeProvider.GetUtcNow().UtcDateTime;
        foreach (var book in books)
            (book.IsPublished, book.UpdatedAtUtc) = (isPublished, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new VisibilityResult(books.Count);
    }

    public async Task<UseCaseResult<PagedResult<SharedBookDto>>> FindNearbyAsync(
        NearbyQuery query, CancellationToken cancellationToken = default)
    {
        if (await community.MyLocationAsync(cancellationToken) is not { } here)
            return NoLocation<PagedResult<SharedBookDto>>();

        var books = await community.NearbyBooksAsync(here, query.RadiusKm, cancellationToken);
        return UseCaseResult.Success(await PageAsync(books, query.Search, query.Skip, query.Take, here, cancellationToken));
    }

    public async Task<SharedBookDto?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var row = await community.Books.AsNoTracking()
            .Where(b => b.Id == id)
            .Select(Community.ToRow)
            .FirstOrDefaultAsync(cancellationToken);
        return row?.ToDto(await community.MyLocationAsync(cancellationToken));
    }

    public async Task<UseCaseResult<PagedResult<SharedBookDto>>> ListOfPersonAsync(
        int personId, SharedBookQuery query, CancellationToken cancellationToken = default)
    {
        if (!await community.IsVisibleAsync(personId, cancellationToken))
            return UseCaseResult.NotFound<PagedResult<SharedBookDto>>();

        var books = community.Books.Where(b => b.OwnerId == personId).OrderBy(b => b.Title).ThenBy(b => b.Id);
        var here = await community.MyLocationAsync(cancellationToken);
        return UseCaseResult.Success(await PageAsync(books, query.Search, query.Skip, query.Take, here, cancellationToken));
    }

    internal static UseCaseResult<T> NoLocation<T>() => UseCaseResult.Invalid<T>(new Dictionary<string, string[]>
    {
        ["location"] = ["Bitte zuerst im Profil einen Standort festlegen."],
    });

    private static async Task<PagedResult<SharedBookDto>> PageAsync(
        IOrderedQueryable<Book> books, string? search, int skip, int take, GeoPoint? here, CancellationToken cancellationToken)
    {
        var found = books.AsNoTracking().Matching(search);
        var totalCount = await found.CountAsync(cancellationToken);
        var rows = await found
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, BookQuery.MaxPageSize))
            .Select(Community.ToRow)
            .ToListAsync(cancellationToken);
        return new PagedResult<SharedBookDto>([.. rows.Select(r => r.ToDto(here))], totalCount);
    }
}
