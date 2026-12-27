using Bookly.Core.Data;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class GetCoverUseCase(
    BooklyDbContext dbContext, CurrentUser user, ILoadCoverUseCase loadCover) : IGetCoverUseCase
{
    public async Task<CoverFile?> ExecuteAsync(int bookId, CancellationToken cancellationToken = default) =>
        await dbContext.Books.AnyAsync(b => b.Id == bookId && b.OwnerId == user.Id, cancellationToken)
            ? await loadCover.ExecuteAsync(bookId, cancellationToken)
            : null;
}
