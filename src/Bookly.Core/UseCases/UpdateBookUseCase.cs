using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class UpdateBookUseCase(
    IBookRepository bookRepository,
    IAuthorRepository authorRepository,
    BooklyDbContext dbContext,
    TimeProvider timeProvider) : IUpdateBookUseCase
{
    public async Task<UseCaseResult<BookDto>> ExecuteAsync(
        int id, BookInput input, CancellationToken cancellationToken = default)
    {
        var errors = BookInputValidator.Validate(input);
        if (errors.Count > 0)
            return UseCaseResult.Invalid<BookDto>(errors);

        var book = await bookRepository.GetBookByIdAsync(id, cancellationToken);
        if (book is null)
            return UseCaseResult.NotFound<BookDto>();

        if ((input.IsPublished ?? book.IsPublished) && !BookInputValidator.IsPublishable(input))
            return UseCaseResult.Invalid<BookDto>(new Dictionary<string, string[]> { ["isPublished"] = [BookInputValidator.NotPublishable] });

        var previousStatus = book.Status;
        book.Apply(input);
        ReadingDates.Fill(book, previousStatus, timeProvider.Today());

        var authors = await authorRepository.ResolveAuthorsAsync(input.Authors, cancellationToken);
        foreach (var removed in book.BookAuthors.Where(ba => !authors.Contains(ba.Author)).ToList())
            book.BookAuthors.Remove(removed);
        foreach (var added in authors.Where(a => book.BookAuthors.All(ba => ba.Author != a)).ToList())
            book.BookAuthors.Add(new BookAuthor { Author = added });

        await bookRepository.UpdateBookAsync(book, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return UseCaseResult.Success(book.ToDto());
    }
}
