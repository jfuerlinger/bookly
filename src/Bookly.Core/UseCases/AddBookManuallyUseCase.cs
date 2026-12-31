using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Isbn;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class AddBookManuallyUseCase(
    IBookRepository bookRepository,
    IAuthorRepository authorRepository,
    BooklyDbContext dbContext,
    LibraryLimit limit,
    TimeProvider timeProvider) : IAddBookManuallyUseCase
{
    public async Task<UseCaseResult<BookDto>> ExecuteAsync(
        AddBookManuallyRequest request, CancellationToken cancellationToken = default)
    {
        var errors = BookInputValidator.Validate(request);

        if (request.IsPublished == true && !BookInputValidator.IsPublishable(request))
            errors["isPublished"] = [BookInputValidator.NotPublishable];

        IsbnValidationResult? isbn = null;
        if (!string.IsNullOrWhiteSpace(request.Isbn))
        {
            isbn = IsbnValidator.Validate(request.Isbn);
            if (!isbn.IsValid)
                errors["isbn"] = [isbn.Error!];
        }

        if (errors.Count > 0)
            return UseCaseResult.Invalid<BookDto>(errors);

        if (isbn is not null
            && await bookRepository.GetBookByIsbnAsync(isbn.NormalizedIsbn!, cancellationToken) is { } existing)
            return UseCaseResult.Conflict<BookDto>("isbn", $"„{existing.Title}“ mit dieser ISBN ist schon in der Bibliothek.");

        if (!await limit.AllowsAsync(1, cancellationToken))
            return UseCaseResult.Conflict<BookDto>("title", LibraryLimit.Message);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var book = new Book
        {
            Isbn10 = isbn?.Isbn10,
            Isbn13 = isbn?.Isbn13,
            NormalizedIsbn = isbn?.NormalizedIsbn,
            Title = request.Title!,
            MetadataSource = "manual",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        book.Apply(request);
        ReadingDates.Fill(book, previousStatus: null, timeProvider.Today());

        foreach (var author in await authorRepository.ResolveAuthorsAsync(request.Authors, cancellationToken))
            book.BookAuthors.Add(new BookAuthor { Author = author });

        await bookRepository.CreateBookAsync(book, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return UseCaseResult.Success(book.ToDto());
    }
}
