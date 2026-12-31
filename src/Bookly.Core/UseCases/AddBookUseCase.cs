using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Isbn;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class AddBookUseCase(
    IBookRepository bookRepository,
    IAuthorRepository authorRepository,
    IIsbnMetadataService metadataService,
    BooklyDbContext dbContext,
    LibraryLimit limit,
    TimeProvider timeProvider) : IAddBookUseCase
{
    public async Task<AddBookResult> ExecuteAsync(
        string isbn,
        string? titleOverride = null,
        IEnumerable<string>? authorOverrides = null,
        ReadingStatus status = ReadingStatus.Unread,
        CancellationToken cancellationToken = default)
    {
        var validation = IsbnValidator.Validate(isbn);
        if (!validation.IsValid)
            return new AddBookResult { Outcome = AddBookOutcome.ValidationFailed, Error = validation.Error };

        var normalizedIsbn = validation.NormalizedIsbn!;
        titleOverride = BookMapper.Clean(titleOverride, BookLimits.Title);

        var existing = await bookRepository.GetBookByIsbnAsync(normalizedIsbn, cancellationToken);
        if (existing is not null)
        {
            if (titleOverride is not null)
            {
                existing.Title = titleOverride;
                await bookRepository.UpdateBookAsync(existing, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            return AlreadyExists(existing);
        }

        if (!await limit.AllowsAsync(1, cancellationToken))
            return new AddBookResult { Outcome = AddBookOutcome.ValidationFailed, Error = LibraryLimit.Message };

        var metadata = await metadataService.ResolveIsbnAsync(normalizedIsbn, cancellationToken);
        var authorNames = authorOverrides?.ToList();

        if (metadata is null && titleOverride is null && authorNames is not { Count: > 0 })
        {
            return new AddBookResult
            {
                Outcome = AddBookOutcome.MetadataNotFound,
                Error = $"Zu ISBN {normalizedIsbn} wurden keine Buchdaten gefunden.",
            };
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var book = new Book
        {
            Isbn10 = validation.Isbn10 ?? ValidIsbn10(metadata?.Isbn10),
            Isbn13 = normalizedIsbn,
            NormalizedIsbn = normalizedIsbn,
            Title = titleOverride ?? BookMapper.Clean(metadata?.Title, BookLimits.Title) ?? normalizedIsbn,
            Subtitle = BookMapper.Clean(metadata?.Subtitle, BookLimits.Subtitle),
            Publisher = BookMapper.Clean(metadata?.Publisher, BookLimits.Publisher),
            PublishedOn = metadata?.PublishedOn,
            Language = metadata?.Language?.Length <= BookLimits.Language ? metadata.Language : null,
            PageCount = metadata?.PageCount is > 0 ? metadata.PageCount : null,
            Description = BookMapper.Clean(metadata?.Description, BookLimits.Description),
            Genres = metadata?.Genres ?? [],
            CoverSmallUrl = ShortUrl(metadata?.CoverSmallUrl),
            CoverMediumUrl = ShortUrl(metadata?.CoverMediumUrl),
            CoverLargeUrl = ShortUrl(metadata?.CoverLargeUrl),
            MetadataSource = metadata?.Source ?? "manual",
            Status = status,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        ReadingDates.Fill(book, previousStatus: null, timeProvider.Today());

        foreach (var author in await authorRepository.ResolveAuthorsAsync(
                     authorNames ?? metadata?.Authors ?? [], cancellationToken))
            book.BookAuthors.Add(new BookAuthor { Author = author });

        await bookRepository.CreateBookAsync(book, cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two scans of the same book at once: the unique index lets only one through.
            dbContext.ChangeTracker.Clear();
            var winner = await bookRepository.GetBookByIsbnAsync(normalizedIsbn, cancellationToken);
            if (winner is null)
                throw;
            return AlreadyExists(winner);
        }

        return new AddBookResult { Outcome = AddBookOutcome.Created, Book = book };
    }

    private static AddBookResult AlreadyExists(Book book) =>
        new() { Outcome = AddBookOutcome.AlreadyExists, Book = book };

    private static string? ValidIsbn10(string? value)
    {
        var isbn = value is null ? "" : IsbnValidator.Sanitize(value);
        return IsbnValidator.IsValidIsbn10(isbn) ? isbn : null;
    }

    private static string? ShortUrl(string? url) => url?.Length <= BookLimits.CoverUrl ? url : null;
}
