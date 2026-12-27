using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bookly.Core.Data;

/// <summary>Used only by `dotnet ef`, so that migrations can be created without a running host.</summary>
internal sealed class BooklyDbContextFactory : IDesignTimeDbContextFactory<BooklyDbContext>
{
    public BooklyDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<BooklyDbContext>().UseNpgsql("Host=localhost;Database=bookly").Options);
}
