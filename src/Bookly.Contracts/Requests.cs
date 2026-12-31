namespace Bookly.Contracts;

public sealed record IsbnScanRequest
{
    public string? Isbn { get; init; }
    public ReadingStatus Status { get; init; }
    /// <summary>Optional: ersetzt den Titel aus dem Katalog.</summary>
    public string? Title { get; init; }
    /// <summary>Optional: ersetzt die Autoren aus dem Katalog.</summary>
    public List<string>? Authors { get; init; }
}

public sealed record AmazonLinkRequest
{
    /// <summary>Link zum Buch bei Amazon, auch ein kurzer aus der App. Text rundherum stört nicht.</summary>
    public string? Link { get; init; }
    public ReadingStatus Status { get; init; }
}

/// <summary>Alle vom Benutzer bearbeitbaren Felder eines Buchs.</summary>
public record BookInput
{
    public string? Title { get; init; }
    public string? Subtitle { get; init; }
    public List<string> Authors { get; init; } = [];
    public string? Publisher { get; init; }
    public DateOnly? PublishedOn { get; init; }
    public string? Language { get; init; }
    public int? PageCount { get; init; }
    public string? Description { get; init; }
    /// <summary>Null lässt die Genres, wie sie sind; bei neuen Büchern kommen sie dann aus den Katalogen.</summary>
    public List<Genre>? Genres { get; init; }
    public ReadingStatus Status { get; init; }
    public int? Rating { get; init; }
    public string? Notes { get; init; }
    public DateOnly? StartedOn { get; init; }
    public DateOnly? FinishedOn { get; init; }
    public string? LentTo { get; init; }
    public DateOnly? LentOn { get; init; }
    /// <summary>Null lässt die Sichtbarkeit, wie sie ist; neue Bücher sind dann privat.</summary>
    public bool? IsPublished { get; init; }

    public static BookInput From(BookDto book) => new()
    {
        Title = book.Title,
        Subtitle = book.Subtitle,
        Authors = book.Authors,
        Publisher = book.Publisher,
        PublishedOn = book.PublishedOn,
        Language = book.Language,
        PageCount = book.PageCount,
        Description = book.Description,
        Genres = book.Genres,
        Status = book.Status,
        Rating = book.Rating,
        Notes = book.Notes,
        StartedOn = book.StartedOn,
        FinishedOn = book.FinishedOn,
        LentTo = book.LentTo,
        LentOn = book.LentOn,
        IsPublished = book.IsPublished,
    };
}

public sealed record AddBookManuallyRequest : BookInput
{
    /// <summary>Optional: ältere Bücher haben keine ISBN.</summary>
    public string? Isbn { get; init; }
}
