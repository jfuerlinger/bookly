namespace Bookly.Contracts;

public sealed record RatingInput
{
    /// <summary>1 bis 5 Sterne; null nimmt die Bewertung zurück.</summary>
    public int? Rating { get; init; }
}

/// <summary>Was die eigenen Bewertungen über den Geschmack sagen, nur für den Benutzer selbst.</summary>
public sealed record TasteDto
{
    public int RatedBooks { get; init; }
    /// <summary>Gelesen, aber noch nicht bewertet.</summary>
    public int UnratedBooks { get; init; }
    /// <summary>Was am besten gefällt, steht vorne.</summary>
    public IReadOnlyList<GenreTaste> Genres { get; init; } = [];
    public IReadOnlyList<AuthorTaste> Authors { get; init; } = [];
}

public sealed record GenreTaste(Genre Genre, int RatedBooks, double AverageRating);

public sealed record AuthorTaste(string Name, int RatedBooks, double AverageRating);

public sealed record RecommendationQuery
{
    public int RadiusKm { get; init; } = NearbyQuery.DefaultRadiusKm;
    public int Skip { get; init; }
    public int Take { get; init; } = 24;
}

/// <param name="Reason">Warum das Buch passen könnte, als Satz für den Benutzer.</param>
public sealed record RecommendationDto(SharedBookDto Book, string Reason);
