namespace Bookly.Contracts;

public sealed record LibraryStatsDto
{
    /// <summary>Bücher im Besitz, also ohne Merkliste.</summary>
    public int OwnedBooks { get; init; }
    public int Unread { get; init; }
    public int Reading { get; init; }
    public int Finished { get; init; }
    public int Wishlist { get; init; }
    public int Lent { get; init; }
    public int FinishedThisYear { get; init; }
    public int PagesReadThisYear { get; init; }
    public double? AverageRating { get; init; }
    public IReadOnlyList<MonthCount> FinishedPerMonth { get; init; } = [];
    public IReadOnlyList<AuthorCount> TopAuthors { get; init; } = [];
}

public sealed record MonthCount(int Year, int Month, int Count);

public sealed record AuthorCount(string Name, int Count);
