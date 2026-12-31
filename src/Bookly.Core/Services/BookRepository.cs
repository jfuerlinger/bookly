using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.Services;

public sealed class BookRepository : IBookRepository
{
    private readonly BooklyDbContext _dbContext;
    private readonly CurrentUser _user;

    public BookRepository(BooklyDbContext dbContext, CurrentUser user)
    {
        _dbContext = dbContext;
        _user = user;
    }

    private IQueryable<Book> Own => _dbContext.Books.Where(b => b.OwnerId == _user.Id);

    public async Task<Book?> GetBookByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await Own
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<Book?> GetBookByIsbnAsync(string normalizedIsbn, CancellationToken cancellationToken = default) =>
        await Own
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .FirstOrDefaultAsync(b => b.NormalizedIsbn == normalizedIsbn, cancellationToken);

    public async Task<(IReadOnlyList<Book> Items, int TotalCount)> QueryBooksAsync(
        BookQuery query, CancellationToken cancellationToken = default)
    {
        var books = Own.AsNoTracking();

        if (query.Status is { } status)
            books = books.Where(b => b.Status == status);

        if (query.LentOnly)
            books = books.Where(b => b.LentTo != null);

        if (query.PublishedOnly)
            books = books.Where(b => b.IsPublished);

        if (query.UnratedOnly)
            books = books.Where(b => b.Status == ReadingStatus.Finished && b.Rating == null);

        books = books.Matching(query.Search);

        var totalCount = await books.CountAsync(cancellationToken);

        var ordered = query.Sort switch
        {
            BookSort.Title => books.OrderBy(b => b.Title),
            BookSort.Author => books.OrderBy(b => b.BookAuthors.Min(ba => ba.Author.Name)).ThenBy(b => b.Title),
            BookSort.Rating => books.OrderByDescending(b => b.Rating ?? 0).ThenBy(b => b.Title),
            _ => books.OrderByDescending(b => b.CreatedAtUtc),
        };

        var items = await ordered
            .ThenBy(b => b.Id)
            .Skip(query.Skip)
            .Take(query.Take)
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Book>> GetAllBooksAsync(CancellationToken cancellationToken = default) =>
        await Own
            .AsNoTracking()
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .OrderBy(b => b.Id)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsWithTitleAndAuthorAsync(
        string title, string? author, CancellationToken cancellationToken = default) =>
        Own.AnyAsync(
            b => b.Title == title
                && (author == null ? !b.BookAuthors.Any() : b.BookAuthors.Any(ba => ba.Author.Name == author)),
            cancellationToken);

    public Task<Book> CreateBookAsync(Book book, CancellationToken cancellationToken = default)
    {
        book.OwnerId = _user.Id;
        _dbContext.Books.Add(book);
        return Task.FromResult(book);
    }

    public Task<Book> UpdateBookAsync(Book book, CancellationToken cancellationToken = default)
    {
        book.UpdatedAtUtc = DateTime.UtcNow;
        return Task.FromResult(book);
    }

    public async Task<bool> DeleteBookAsync(int id, CancellationToken cancellationToken = default)
    {
        var book = await Own.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (book is null)
            return false;

        _dbContext.Books.Remove(book);
        return true;
    }
}
