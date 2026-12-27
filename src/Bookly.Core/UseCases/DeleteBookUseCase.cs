using Bookly.Core.Data;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class DeleteBookUseCase(IBookRepository bookRepository, BooklyDbContext dbContext) : IDeleteBookUseCase
{
    public async Task<bool> ExecuteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!await bookRepository.DeleteBookAsync(id, cancellationToken))
            return false;

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
