using Bookly.Contracts;

namespace Bookly.Ui.Services;

/// <summary>Editable state behind the book form.</summary>
public sealed class BookFormModel
{
    private const char AuthorSeparator = ';';
    private IReadOnlyList<Genre> _originalGenres = [];

    public string? Title { get; set; }
    public string? Subtitle { get; set; }
    public string? Authors { get; set; }
    public string? Isbn { get; set; }
    public List<Genre> Genres { get; private init; } = [];
    public ReadingStatus Status { get; set; }
    public int? PageCount { get; set; }
    public string? Publisher { get; set; }
    public DateOnly? PublishedOn { get; set; }
    public string? Language { get; set; }
    public DateOnly? StartedOn { get; set; }
    public DateOnly? FinishedOn { get; set; }
    public string? Description { get; set; }

    public static BookFormModel From(BookDto book) => new()
    {
        Title = book.Title,
        Subtitle = book.Subtitle,
        Authors = string.Join($"{AuthorSeparator} ", book.Authors),
        Genres = [.. book.Genres],
        _originalGenres = book.Genres,
        Status = book.Status,
        PageCount = book.PageCount,
        Publisher = book.Publisher,
        PublishedOn = book.PublishedOn,
        Language = book.Language,
        StartedOn = book.StartedOn,
        FinishedOn = book.FinishedOn,
        Description = book.Description,
    };

    /// <summary>Overlays the form on <paramref name="original"/>, so fields not in the form survive.</summary>
    public T ApplyTo<T>(T original) where T : BookInput => original with
    {
        Title = Title,
        Subtitle = Subtitle,
        Authors = [.. (Authors ?? "").Split(
            AuthorSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)],
        // Untouched genres stay open for what the catalogs find later
        Genres = Genres.SequenceEqual(_originalGenres) ? null : Genres,
        Status = Status,
        PageCount = PageCount,
        Publisher = Publisher,
        PublishedOn = PublishedOn,
        Language = Language,
        StartedOn = StartedOn,
        FinishedOn = FinishedOn,
        Description = Description,
    };
}
