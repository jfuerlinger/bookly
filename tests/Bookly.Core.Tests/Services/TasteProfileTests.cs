using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.Tests.Services;

public class TasteProfileTests
{
    private static TasteBook Book(string title, string author, int? rating, params Genre[] genres) =>
        new(title, [author], genres, rating);

    [Fact]
    public void WithoutRatings_NothingMatches()
    {
        var taste = new TasteProfile([Book("Momo", "Ende", null, Genre.Fantasy)]);

        Assert.Equal(0, taste.RatedBooks);
        Assert.Empty(taste.Genres);
        Assert.Null(taste.Match(Book("Jim Knopf", "Ende", null, Genre.Fantasy)));
    }

    [Fact]
    public void SameAuthor_BeatsSameGenre_AndNamesTheBestRatedBook()
    {
        var taste = new TasteProfile(
        [
            Book("Momo", "Michael Ende", 4, Genre.Fantasy),
            Book("Die unendliche Geschichte", "Michael Ende", 5, Genre.Fantasy),
        ]);

        var author = taste.Match(Book("Jim Knopf", "Michael  Ende", null, Genre.Fantasy))!.Value;
        var genre = taste.Match(Book("Der Hobbit", "Tolkien", null, Genre.Fantasy))!.Value;

        Assert.True(author.Score > genre.Score);
        Assert.Equal("Auch von Michael Ende, wie „Die unendliche Geschichte“", author.Reason);
        Assert.Equal("Fantasy, wie „Die unendliche Geschichte“", genre.Reason);
    }

    [Fact]
    public void Dislikes_CountAgainstABook()
    {
        var taste = new TasteProfile(
        [
            Book("Gut", "A", 5, Genre.Crime),
            Book("Schlecht", "B", 1, Genre.Crime),
            Book("Schlimm", "C", 1, Genre.Romance),
        ]);

        Assert.Null(taste.Match(Book("Neu", "B", null, Genre.Crime)));
        Assert.Null(taste.Match(Book("Neu", "D", null, Genre.Romance)));
        Assert.NotNull(taste.Match(Book("Neu", "A", null, Genre.Crime)));
    }

    [Fact]
    public void ThreeStars_AreNeutral()
    {
        var taste = new TasteProfile([Book("Geht so", "A", 3, Genre.Crime)]);

        Assert.Null(taste.Match(Book("Neu", "A", null, Genre.Crime)));
    }

    [Fact]
    public void MoreRatings_GiveMoreCertainty()
    {
        var one = new TasteProfile([Book("1", "A", 5, Genre.Crime)]);
        var three = new TasteProfile([Book("1", "A", 5, Genre.Crime), Book("2", "B", 5, Genre.Crime), Book("3", "C", 5, Genre.Crime)]);
        var candidate = Book("Neu", "D", null, Genre.Crime);

        Assert.True(three.Match(candidate)!.Value.Score > one.Match(candidate)!.Value.Score);
    }

    [Fact]
    public void Taste_ListsBestFirst()
    {
        var taste = new TasteProfile(
        [
            Book("1", "A", 2, Genre.Romance), Book("2", "B", 5, Genre.Crime, Genre.Historical), Book("3", "B", 4, Genre.Crime),
        ]);

        Assert.Equal([new GenreTaste(Genre.Crime, 2, 4.5), new(Genre.Historical, 1, 5), new(Genre.Romance, 1, 2)], taste.Genres);
        Assert.Equal([new AuthorTaste("B", 2, 4.5), new("A", 1, 2)], taste.Authors);
    }
}
