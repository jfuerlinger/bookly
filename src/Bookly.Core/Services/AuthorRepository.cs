using Bookly.Core.Data;
using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.Services;

public sealed class AuthorRepository : IAuthorRepository
{
    private readonly BooklyDbContext _dbContext;
    private readonly CurrentUser _user;

    public AuthorRepository(BooklyDbContext dbContext, CurrentUser user)
    {
        _dbContext = dbContext;
        _user = user;
    }

    private IQueryable<Author> Own => _dbContext.Authors.Where(a => a.OwnerId == _user.Id);

    public async Task<Author?> GetAuthorByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await Own
            .Include(a => a.BookAuthors)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<Author?> GetAuthorByNameAsync(string name, CancellationToken cancellationToken = default) =>
        await Own
            .Include(a => a.BookAuthors)
            .FirstOrDefaultAsync(a => a.Name == name, cancellationToken);

    public Task<Author> CreateAuthorAsync(Author author, CancellationToken cancellationToken = default)
    {
        author.OwnerId = _user.Id;
        _dbContext.Authors.Add(author);
        return Task.FromResult(author);
    }

    public Task<Author> UpdateAuthorAsync(Author author, CancellationToken cancellationToken = default)
    {
        _dbContext.Authors.Update(author);
        return Task.FromResult(author);
    }

    public async Task<bool> DeleteAuthorAsync(int id, CancellationToken cancellationToken = default)
    {
        var author = await Own.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (author is null)
            return false;

        _dbContext.Authors.Remove(author);
        return true;
    }
}
