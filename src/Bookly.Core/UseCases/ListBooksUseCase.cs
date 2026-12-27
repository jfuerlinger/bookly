using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class ListBooksUseCase(IBookRepository bookRepository) : IListBooksUseCase
{
    public async Task<PagedResult<BookDto>> ExecuteAsync(
        BookQuery query, CancellationToken cancellationToken = default)
    {
        var bounded = query with
        {
            Skip = Math.Max(0, query.Skip),
            Take = Math.Clamp(query.Take, 1, BookQuery.MaxPageSize),
        };

        var (items, totalCount) = await bookRepository.QueryBooksAsync(bounded, cancellationToken);
        return new PagedResult<BookDto>([.. items.Select(b => b.ToDto())], totalCount);
    }
}
