using Bookly.Contracts;

namespace Bookly.Core.Entities;

public class Book
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public User? Owner { get; set; }

    public string? Isbn10 { get; set; }
    public string? Isbn13 { get; set; }
    public string? NormalizedIsbn { get; set; }

    public required string Title { get; set; }
    public string? Subtitle { get; set; }
    public string? Publisher { get; set; }
    public DateOnly? PublishedOn { get; set; }
    public string? Language { get; set; }
    public int? PageCount { get; set; }
    public string? Description { get; set; }

    public string? CoverSmallUrl { get; set; }
    public string? CoverMediumUrl { get; set; }
    public string? CoverLargeUrl { get; set; }
    /// <summary>After an unsuccessful attempt: not before this time again.</summary>
    public DateTime? CoverRetryAtUtc { get; set; }

    public required string MetadataSource { get; set; }

    public ReadingStatus Status { get; set; }
    public int? Rating { get; set; }
    public string? Notes { get; set; }
    public DateOnly? StartedOn { get; set; }
    public DateOnly? FinishedOn { get; set; }
    public string? LentTo { get; set; }
    public DateOnly? LentOn { get; set; }

    public bool IsPublished { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<BookAuthor> BookAuthors { get; set; } = [];
}
