using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class RateBookUseCase(IBookRepository bookRepository, BooklyDbContext dbContext) : IRateBookUseCase
{
    public async Task<UseCaseResult<BookDto>> ExecuteAsync(
        int id, RatingInput input, CancellationToken cancellationToken = default)
    {
        if (BookInputValidator.CheckRating(input.Rating) is { } error)
            return UseCaseResult.Invalid<BookDto>(new Dictionary<string, string[]> { ["rating"] = [error] });

        var book = await bookRepository.GetBookByIdAsync(id, cancellationToken);
        if (book is null)
            return UseCaseResult.NotFound<BookDto>();

        book.Rating = input.Rating;
        await bookRepository.UpdateBookAsync(book, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(book.ToDto());
    }
}
