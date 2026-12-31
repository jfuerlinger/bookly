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
        {
            return UseCaseResult.Invalid<PagedResult<SharedBookDto>>(new Dictionary<string, string[]>
            {
                ["location"] = ["Bitte zuerst im Profil einen Standort festlegen."],
            });
        }

        var radius = Math.Clamp(query.RadiusKm, 1, NearbyQuery.MaxRadiusKm);
        var degrees = radius / Geo.KmPerDegree + 0.01;
        var candidates = await community.People
            .Where(p => p.Longitude != null && p.Latitude >= here.Latitude - degrees && p.Latitude <= here.Latitude + degrees)
            .Select(p => new { p.Id, p.Latitude, p.Longitude })
            .ToListAsync(cancellationToken);
        var owners = candidates
            .Where(p => Community.Distance(here, p.Latitude, p.Longitude) <= radius)
            .Select(p => p.Id)
            .ToList();

        // On a small area the earth is flat, which is precise enough for sorting
        var (latitude, longitude) = here;
        var stretch = Math.Cos(double.DegreesToRadians(latitude));
        var books = community.Books.Where(b => owners.Contains(b.OwnerId))
            .OrderBy(b =>
                (b.Owner!.Latitude!.Value - latitude) * (b.Owner.Latitude.Value - latitude)
                + (b.Owner.Longitude!.Value - longitude) * stretch * ((b.Owner.Longitude.Value - longitude) * stretch))
            .ThenBy(b => b.Title).ThenBy(b => b.Id);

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
