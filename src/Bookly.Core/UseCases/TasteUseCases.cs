using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class GetTasteUseCase(BooklyDbContext dbContext, CurrentUser user) : IGetTasteUseCase
{
    public async Task<TasteDto> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var rated = await dbContext.Books.AsNoTracking()
            .Where(b => b.OwnerId == me && b.Rating != null)
            .Select(b => new { b.Title, Authors = b.BookAuthors.Select(ba => ba.Author.Name).ToList(), b.Genres, b.Rating })
            .ToListAsync(cancellationToken);
        var taste = new TasteProfile(rated.Select(b => new TasteBook(b.Title, b.Authors, b.Genres, b.Rating)));
        return new TasteDto
        {
            RatedBooks = taste.RatedBooks,
            UnratedBooks = await dbContext.Books.CountAsync(
                b => b.OwnerId == me && b.Status == ReadingStatus.Finished && b.Rating == null, cancellationToken),
            Genres = taste.Genres,
            Authors = taste.Authors,
        };
    }
}

public sealed class RecommendBooksUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community) : IRecommendBooksUseCase
{
    /// <summary>Enough for a whole district; the nearest are looked at first.</summary>
    private const int MaxCandidates = 5000;
    private const string OnWishlist = "Steht auf deiner Merkliste";

    public async Task<UseCaseResult<PagedResult<RecommendationDto>>> ExecuteAsync(
        RecommendationQuery query, CancellationToken cancellationToken = default)
    {
        if (await community.MyLocationAsync(cancellationToken) is not { } here)
            return SharedBooksUseCase.NoLocation<PagedResult<RecommendationDto>>();

        var me = user.Id;
        var mine = await dbContext.Books.AsNoTracking()
            .Where(b => b.OwnerId == me)
            .Select(b => new
            {
                b.Title, b.NormalizedIsbn, b.Status, b.Genres, b.Rating,
                Authors = b.BookAuthors.Select(ba => ba.Author.Name).ToList(),
            })
            .ToListAsync(cancellationToken);
        var taste = new TasteProfile(mine.Select(b => new TasteBook(b.Title, b.Authors, b.Genres, b.Rating)));

        // Several entries per book: one for the ISBN, and one per author, because editions differ
        var known = new Dictionary<string, bool>();
        foreach (var book in mine)
        {
            var isWish = book.Status == ReadingStatus.Wishlist;
            foreach (var key in Keys(book.NormalizedIsbn, book.Title, book.Authors))
                known[key] = isWish && known.GetValueOrDefault(key, true);
        }

        var nearby = await community.NearbyBooksAsync(here, query.RadiusKm, cancellationToken);
        var candidates = await nearby.AsNoTracking()
            .Take(MaxCandidates)
            .Select(b => new
            {
                b.Id, b.Title, b.NormalizedIsbn, b.Genres,
                Authors = b.BookAuthors.Select(ba => ba.Author.Name).ToList(),
            })
            .ToListAsync(cancellationToken);

        var matches = new List<(int Id, double Score, string Reason)>();
        var offered = new HashSet<string>();
        foreach (var book in candidates)
        {
            var keys = Keys(book.NormalizedIsbn, book.Title, book.Authors).ToList();
            var isWish = false;
            if (keys.Where(known.ContainsKey).Select(k => (bool?)known[k]).Min() is { } wish)
            {
                if (!wish)
                    continue;
                isWish = true;
            }
            var match = isWish
                ? (Score: double.MaxValue, Reason: OnWishlist)
                : taste.Match(new TasteBook(book.Title, book.Authors, book.Genres));
            // Of the same book only the nearest copy
            if (match is { } found && !keys.Any(offered.Contains))
            {
                offered.UnionWith(keys);
                matches.Add((book.Id, found.Score, found.Reason));
            }
        }

        // A stable sort, so equally good books stay ordered by distance
        var page = matches.OrderByDescending(m => Math.Round(m.Score, 1))
            .Skip(Math.Max(0, query.Skip))
            .Take(Math.Clamp(query.Take, 1, BookQuery.MaxPageSize))
            .ToList();
        var ids = page.Select(m => m.Id).ToList();
        var rows = await community.Books.AsNoTracking()
            .Where(b => ids.Contains(b.Id))
            .Select(Community.ToRow)
            .ToDictionaryAsync(r => r.Book.Id, cancellationToken);

        return UseCaseResult.Success(new PagedResult<RecommendationDto>(
            [.. page.Where(m => rows.ContainsKey(m.Id)).Select(m => new RecommendationDto(rows[m.Id].ToDto(here), m.Reason))],
            matches.Count));
    }

    private static IEnumerable<string> Keys(string? isbn, string title, IReadOnlyCollection<string> authors)
    {
        if (isbn is not null)
            yield return isbn;
        foreach (var author in authors.DefaultIfEmpty(""))
            yield return $"{TasteProfile.Key(title)}/{TasteProfile.Key(author)}";
    }
}
