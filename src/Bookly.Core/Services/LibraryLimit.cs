using Bookly.Core.Data;
using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.Services;

/// <summary>Keeps a single user from filling the database.</summary>
public sealed class LibraryLimit(BooklyDbContext dbContext, CurrentUser user)
{
    public static string Message => $"Mehr als {UserLimits.Books:N0} Bücher sind in einer Bibliothek nicht möglich.";

    public async Task<bool> AllowsAsync(int additionalBooks, CancellationToken cancellationToken)
    {
        var me = user.Id;
        return await dbContext.Books.CountAsync(b => b.OwnerId == me, cancellationToken) + additionalBooks <= UserLimits.Books;
    }
}
