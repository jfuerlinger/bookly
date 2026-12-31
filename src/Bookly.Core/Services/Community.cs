using System.Linq.Expressions;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.Services;

/// <summary>
/// The only place that decides what a user may see of others. Every use case about other people
/// starts from these queries, so that a block or a private book cannot be bypassed.
/// </summary>
public sealed class Community(BooklyDbContext dbContext, CurrentUser user)
{
    /// <summary>Everyone with a name, except oneself, suspended accounts and those with a block in either direction.</summary>
    public IQueryable<User> People
    {
        get
        {
            var me = user.Id;
            return dbContext.Users.Where(u => u.Id != me && u.Name != null && u.SuspendedAtUtc == null
                && !dbContext.Blocks.Any(b =>
                    (b.BlockerId == me && b.BlockedId == u.Id) || (b.BlockerId == u.Id && b.BlockedId == me)));
        }
    }

    /// <summary>Published books of these people. Books on a wish list are not theirs yet.</summary>
    public IQueryable<Book> Books
    {
        get
        {
            var people = People;
            return dbContext.Books.Where(b =>
                b.IsPublished && b.Status != ReadingStatus.Wishlist && people.Any(p => p.Id == b.OwnerId));
        }
    }

    /// <summary>Books of people within the radius, the nearest first.</summary>
    public async Task<IOrderedQueryable<Book>> NearbyBooksAsync(
        GeoPoint here, int radiusKm, CancellationToken cancellationToken)
    {
        var radius = Math.Clamp(radiusKm, 1, NearbyQuery.MaxRadiusKm);
        var degrees = radius / Geo.KmPerDegree + 0.01;
        var candidates = await People
            .Where(p => p.Longitude != null && p.Latitude >= here.Latitude - degrees && p.Latitude <= here.Latitude + degrees)
            .Select(p => new { p.Id, p.Latitude, p.Longitude })
            .ToListAsync(cancellationToken);
        var owners = candidates
            .Where(p => Distance(here, p.Latitude, p.Longitude) <= radius)
            .Select(p => p.Id)
            .ToList();

        // On a small area the earth is flat, which is precise enough for sorting
        var (latitude, longitude) = here;
        var stretch = Math.Cos(double.DegreesToRadians(latitude));
        return Books.Where(b => owners.Contains(b.OwnerId))
            .OrderBy(b =>
                (b.Owner!.Latitude!.Value - latitude) * (b.Owner.Latitude.Value - latitude)
                + (b.Owner.Longitude!.Value - longitude) * stretch * ((b.Owner.Longitude.Value - longitude) * stretch))
            .ThenBy(b => b.Title).ThenBy(b => b.Id);
    }

    public Task<bool> IsVisibleAsync(int personId, CancellationToken cancellationToken) =>
        People.AnyAsync(p => p.Id == personId, cancellationToken);

    public async Task<GeoPoint?> MyLocationAsync(CancellationToken cancellationToken)
    {
        var me = user.Id;
        var location = await dbContext.Users.Where(u => u.Id == me)
            .Select(u => new { u.Latitude, u.Longitude })
            .FirstOrDefaultAsync(cancellationToken);
        return Point(location?.Latitude, location?.Longitude);
    }

    public async Task<List<PersonDto>> ToDtosAsync(IQueryable<User> people, CancellationToken cancellationToken)
    {
        var me = user.Id;
        var books = Books;
        var here = await MyLocationAsync(cancellationToken);
        var rows = await people.AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Latitude,
                p.Longitude,
                Books = books.Count(b => b.OwnerId == p.Id),
                // Two single values instead of one row, which SQLite (demo) could not translate
                RequestedById = dbContext.Friendships
                    .Where(f => (f.LowerId == me && f.HigherId == p.Id) || (f.LowerId == p.Id && f.HigherId == me))
                    .Select(f => (int?)f.RequestedById)
                    .FirstOrDefault(),
                IsFriend = dbContext.Friendships.Any(f => f.AcceptedAtUtc != null
                    && ((f.LowerId == me && f.HigherId == p.Id) || (f.LowerId == p.Id && f.HigherId == me))),
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(p => new PersonDto
            {
                Id = p.Id,
                Name = p.Name!,
                PublishedBooks = p.Books,
                DistanceKm = Distance(here, p.Latitude, p.Longitude),
                Relationship = p.RequestedById switch
                {
                    null => Relationship.None,
                    _ when p.IsFriend => Relationship.Friend,
                    var by => by == me ? Relationship.RequestSent : Relationship.RequestReceived,
                },
            }),
        ];
    }

    /// <summary>What others may know about a book. Anything not listed here stays private.</summary>
    internal static readonly Expression<Func<Book, SharedBookRow>> ToRow = b => new SharedBookRow(
        new SharedBookDto
        {
            Id = b.Id,
            Title = b.Title,
            Subtitle = b.Subtitle,
            Authors = b.BookAuthors.Select(ba => ba.Author.Name).ToList(),
            Isbn = b.NormalizedIsbn,
            Publisher = b.Publisher,
            PublishedOn = b.PublishedOn,
            Language = b.Language,
            PageCount = b.PageCount,
            Description = b.Description,
            Genres = b.Genres,
            IsLent = b.LentTo != null,
            OwnerId = b.OwnerId,
            OwnerName = b.Owner!.Name!,
        },
        b.CoverLargeUrl ?? b.CoverMediumUrl ?? b.CoverSmallUrl,
        b.Owner!.Latitude,
        b.Owner!.Longitude);

    internal static int? Distance(GeoPoint? here, double? latitude, double? longitude) =>
        here is { } from && Point(latitude, longitude) is { } to ? Geo.DistanceKm(from, to) : null;

    private static GeoPoint? Point(double? latitude, double? longitude) =>
        latitude is { } lat && longitude is { } lon ? new GeoPoint(lat, lon) : null;
}

internal sealed record SharedBookRow(SharedBookDto Book, string? CoverUrl, double? Latitude, double? Longitude)
{
    public SharedBookDto ToDto(GeoPoint? here) => Book with
    {
        CoverPath = IHasCover.PathFor(Book.Id, CoverUrl),
        DistanceKm = Community.Distance(here, Latitude, Longitude),
    };
}
