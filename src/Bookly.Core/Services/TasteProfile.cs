using Bookly.Contracts;

namespace Bookly.Core.Services;

/// <summary>A book as far as it matters for comparing.</summary>
public sealed record TasteBook(string Title, IReadOnlyList<string> Authors, IReadOnlyList<Genre> Genres, int? Rating = null);

/// <summary>
/// The taste of one user, derived only from their own ratings. Three stars are neutral, more speak for
/// an author or genre, fewer against it. It is calculated when needed and never stored.
/// </summary>
public sealed class TasteProfile
{
    /// <summary>With few ratings nothing is certain yet; a genre says less about a book than its author.</summary>
    private const double GenreDoubt = 1, AuthorDoubt = 0.5;

    private const double MinScore = 0.1;

    private readonly List<TasteBook> _rated;
    private readonly Dictionary<Genre, Liking> _genres;
    private readonly Dictionary<string, Liking> _authors;

    public TasteProfile(IEnumerable<TasteBook> books)
    {
        _rated = [.. books.Where(b => b.Rating is not null)];
        _genres = _rated.SelectMany(b => b.Genres.Distinct().Select(g => (Key: g, Rating: b.Rating!.Value)))
            .GroupBy(x => x.Key, x => x.Rating)
            .ToDictionary(g => g.Key, g => Liking.From("", g, GenreDoubt));
        _authors = _rated.SelectMany(b => b.Authors.DistinctBy(Key).Select(a => (Name: a, Rating: b.Rating!.Value)))
            .GroupBy(x => Key(x.Name))
            .ToDictionary(g => g.Key, g => Liking.From(g.First().Name, g.Select(x => x.Rating), AuthorDoubt));
    }

    public int RatedBooks => _rated.Count;

    public IReadOnlyList<GenreTaste> Genres =>
    [
        .. _genres.OrderByDescending(g => g.Value.Score).ThenByDescending(g => g.Value.Count).ThenBy(g => g.Key)
            .Select(g => new GenreTaste(g.Key, g.Value.Count, g.Value.Average)),
    ];

    public IReadOnlyList<AuthorTaste> Authors =>
    [
        .. _authors.Values.OrderByDescending(a => a.Score).ThenByDescending(a => a.Count).ThenBy(a => a.Name, StringComparer.Ordinal)
            .Select(a => new AuthorTaste(a.Name, a.Count, a.Average)),
    ];

    /// <returns>Null if nothing speaks for the book.</returns>
    public (double Score, string Reason)? Match(TasteBook book)
    {
        var authors = book.Authors.Select(a => _authors.GetValueOrDefault(Key(a))).OfType<Liking>().ToList();
        var author = authors.MaxBy(a => Math.Abs(a.Score));
        // Unknown genres count as neutral and so weaken the known ones
        var genres = book.Genres.Count == 0 ? 0 : book.Genres.Average(g => _genres.GetValueOrDefault(g)?.Score ?? 0);
        var score = (author?.Score ?? 0) + genres;
        if (score < MinScore)
            return null;

        if (author is { Score: > 0 } && Best(b => b.Authors.Any(a => Key(a) == Key(author.Name)) ? 1 : 0) is { } sameAuthor)
            return (score, $"Auch von {author.Name}, wie „{sameAuthor.Title}“");

        return Best(b => b.Genres.Intersect(book.Genres).Count()) is { } similar
            ? (score, $"{Common(book, similar).Label()}, wie „{similar.Title}“")
            : null;
    }

    private Genre Common(TasteBook book, TasteBook similar) =>
        book.Genres.Intersect(similar.Genres).MaxBy(g => _genres[g].Score);

    /// <summary>The best rated book the user liked and that has something in common.</summary>
    private TasteBook? Best(Func<TasteBook, int> common) =>
        _rated.Where(b => b.Rating > Liking.Neutral)
            .Select(b => (Book: b, Common: common(b)))
            .Where(x => x.Common > 0)
            .OrderByDescending(x => x.Common).ThenByDescending(x => x.Book.Rating)
            .Select(x => x.Book)
            .FirstOrDefault();

    /// <summary>"J.R.R. Tolkien" and "J. R. R. Tolkien" are the same.</summary>
    internal static string Key(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private sealed record Liking(string Name, int Count, double Average, double Score)
    {
        public const int Neutral = 3;

        public static Liking From(string name, IEnumerable<int> ratings, double doubt)
        {
            var all = ratings.ToList();
            return new Liking(name, all.Count, all.Average(), all.Sum(r => (r - Neutral) / 2.0) / (all.Count + doubt));
        }
    }
}
