using Bookly.Contracts;
using Bookly.Core.Entities;

namespace Bookly.Core.Services;

public interface IBookRepository
{
    Task<Book?> GetBookByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Book?> GetBookByIsbnAsync(string normalizedIsbn, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Book> Items, int TotalCount)> QueryBooksAsync(BookQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Book>> GetAllBooksAsync(CancellationToken cancellationToken = default);
    Task<bool> ExistsWithTitleAndAuthorAsync(string title, string? author, CancellationToken cancellationToken = default);
    Task<Book> CreateBookAsync(Book book, CancellationToken cancellationToken = default);
    Task<Book> UpdateBookAsync(Book book, CancellationToken cancellationToken = default);
    Task<bool> DeleteBookAsync(int id, CancellationToken cancellationToken = default);
}
