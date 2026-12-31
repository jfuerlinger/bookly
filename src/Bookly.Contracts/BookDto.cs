namespace Bookly.Contracts;

public sealed record BookDto : IHasCover
{
    public int Id { get; init; }
    public string? Isbn10 { get; init; }
    public string? Isbn13 { get; init; }
    /// <summary>ISBN-13 ohne Trennzeichen; null bei Büchern ohne ISBN.</summary>
    public string? NormalizedIsbn { get; init; }
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public List<string> Authors { get; init; } = [];
    public string? Publisher { get; init; }
    public DateOnly? PublishedOn { get; init; }
    public string? Language { get; init; }
    public int? PageCount { get; init; }
    public string? Description { get; init; }
    public List<Genre> Genres { get; init; } = [];
    public string? CoverSmallUrl { get; init; }
    public string? CoverMediumUrl { get; init; }
    public string? CoverLargeUrl { get; init; }

    public string? CoverPath => IHasCover.PathFor(Id, CoverLargeUrl ?? CoverMediumUrl ?? CoverSmallUrl);

    public required string MetadataSource { get; init; }
    public ReadingStatus Status { get; init; }
    public int? Rating { get; init; }
    public string? Notes { get; init; }
    public DateOnly? StartedOn { get; init; }
    public DateOnly? FinishedOn { get; init; }
    public string? LentTo { get; init; }
    public DateOnly? LentOn { get; init; }
    /// <summary>Andere Benutzer sehen das Buch, ohne Notizen, Bewertung, Lesestatus und Ausborger.</summary>
    public bool IsPublished { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}
