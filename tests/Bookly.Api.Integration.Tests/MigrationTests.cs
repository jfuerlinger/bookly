using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Bookly.Api.Integration.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class MigrationTests(PostgresContainer postgres)
{
    [Fact]
    public async Task ExistingLibrary_SurvivesTheUpgrade()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "bookly_upgrade" }.ToString();
        await using var db = new BooklyDbContext(
            new DbContextOptionsBuilder<BooklyDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.EnsureDeletedAsync(ct);

        var beforeUpgrade = db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_AddReadingAndLending")).Last();
        await db.GetService<IMigrator>().MigrateAsync(beforeUpgrade, ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "Books" ("NormalizedIsbn", "Title", "MetadataSource", "CreatedAtUtc", "UpdatedAtUtc")
            VALUES ('9780306406157', 'Mit ISBN', 'openlibrary', now(), now()), ('MANUAL1234567', 'Von Hand', 'manual', now(), now())
            """, ct);

        await db.Database.MigrateAsync(ct);

        var isbns = await db.Books.OrderBy(b => b.Title).Select(b => b.NormalizedIsbn).ToListAsync(ct);
        Assert.Equal(["9780306406157", null], isbns);
    }

    [Fact]
    public async Task BooksWithoutCover_AreDueAgainAfterTheUpgrade()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "bookly_covers" }.ToString();
        await using var db = new BooklyDbContext(
            new DbContextOptionsBuilder<BooklyDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.EnsureDeletedAsync(ct);

        var beforeUpgrade = db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_RetryMissingCovers")).Last();
        await db.GetService<IMigrator>().MigrateAsync(beforeUpgrade, ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "Books" ("NormalizedIsbn", "Title", "MetadataSource", "CreatedAtUtc", "UpdatedAtUtc", "CoverRetryAtUtc")
            VALUES ('9780306406157', 'Ohne Cover', 'openlibrary', now(), now(), now() + interval '7 days')
            """, ct);

        await db.Database.MigrateAsync(ct);

        Assert.Null((await db.Books.SingleAsync(ct)).CoverRetryAtUtc);
    }
}
