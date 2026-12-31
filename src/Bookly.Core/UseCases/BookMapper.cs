using Bookly.Contracts;
using Bookly.Core.Entities;

namespace Bookly.Core.UseCases;

public static class BookMapper
{
    public static BookDto ToDto(this Book book) => new()
    {
        Id = book.Id,
        Isbn10 = book.Isbn10,
        Isbn13 = book.Isbn13,
        NormalizedIsbn = book.NormalizedIsbn,
        Title = book.Title,
        Subtitle = book.Subtitle,
        Authors = [.. book.BookAuthors.Select(ba => ba.Author.Name)],
        Publisher = book.Publisher,
        PublishedOn = book.PublishedOn,
        Language = book.Language,
        PageCount = book.PageCount,
        Description = book.Description,
        Genres = [.. book.Genres],
        CoverSmallUrl = book.CoverSmallUrl,
        CoverMediumUrl = book.CoverMediumUrl,
        CoverLargeUrl = book.CoverLargeUrl,
        MetadataSource = book.MetadataSource,
        Status = book.Status,
        Rating = book.Rating,
        Notes = book.Notes,
        StartedOn = book.StartedOn,
        FinishedOn = book.FinishedOn,
        LentTo = book.LentTo,
        LentOn = book.LentOn,
        IsPublished = book.IsPublished,
        CreatedAtUtc = book.CreatedAtUtc,
        UpdatedAtUtc = book.UpdatedAtUtc,
    };

    /// <summary>Copies the user-editable fields; authors are resolved separately.</summary>
    internal static void Apply(this Book book, BookInput input)
    {
        book.Title = input.Title!.Trim();
        book.Subtitle = Clean(input.Subtitle);
        book.Publisher = Clean(input.Publisher);
        book.PublishedOn = input.PublishedOn;
        book.Language = Clean(input.Language);
        book.PageCount = input.PageCount;
        book.Description = Clean(input.Description);
        if (input.Genres is { } genres)
        {
            var chosen = genres.Distinct().ToList();
            // Forms send back what they were given; only a change is a decision of the user
            if (!chosen.SequenceEqual(book.Genres))
                (book.Genres, book.GenresRetryAtUtc) = (chosen, Book.Never);
        }
        book.Status = input.Status;
        book.Rating = input.Rating;
        book.Notes = Clean(input.Notes);
        book.StartedOn = input.StartedOn;
        book.FinishedOn = input.FinishedOn;
        book.LentTo = Clean(input.LentTo);
        book.LentOn = book.LentTo is null ? null : input.LentOn;
        book.IsPublished = input.IsPublished ?? book.IsPublished;
    }

    internal static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>For external data, where a too long text is no reason to reject the book.</summary>
    internal static string? Clean(string? value, int maxLength)
    {
        var clean = Clean(value);
        return clean?.Length > maxLength ? clean[..(maxLength - 1)] + "…" : clean;
    }
}
