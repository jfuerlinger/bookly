using System.Net.Http.Json;
using Bookly.Api.Integration.Tests.Infrastructure;
using Bookly.Api.Security;
using Bookly.Contracts;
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
    public async Task BooksFromBeforeTheUsers_GoToTheFirstOwnerOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        const string key = "0123456789abcdef0123456789abcdef";
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "bookly_users" }.ToString();
        await using var db = new BooklyDbContext(
            new DbContextOptionsBuilder<BooklyDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.EnsureDeletedAsync(ct);
        var beforeUpgrade = db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_AddUsers")).Last();
        await db.GetService<IMigrator>().MigrateAsync(beforeUpgrade, ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "Books" ("NormalizedIsbn", "Title", "MetadataSource", "CreatedAtUtc", "UpdatedAtUtc")
            VALUES ('9780306406157', 'Alt', 'openlibrary', now(), now());
            INSERT INTO "Authors" ("Name") VALUES ('Alt');
            """, ct);

        await using (var unconfigured = new BooklyApiFactory(connectionString, key))
            Assert.Contains("FirstOwner", Assert.Throws<InvalidOperationException>(() => unconfigured.CreateClient()).Message);

        await using var factory = new BooklyApiFactory(connectionString, key, firstOwner: "Owner@Example.com");
        Assert.Equal(0, await CountBooksAsync("someone@example.com"));
        Assert.Equal(1, await CountBooksAsync("owner@example.com"));

        async Task<int> CountBooksAsync(string email)
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, key);
            client.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode(email));
            return (await client.GetFromJsonAsync<PagedResult<BookDto>>("/api/library/books", ct))!.TotalCount;
        }
    }

    [Fact]
    public async Task ExistingUsers_DoNotGetTheWelcomeTour()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "bookly_tour" }.ToString();
        await using var db = new BooklyDbContext(
            new DbContextOptionsBuilder<BooklyDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.EnsureDeletedAsync(ct);
        var beforeUpgrade = db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_AddWelcomeTour")).Last();
        await db.GetService<IMigrator>().MigrateAsync(beforeUpgrade, ct);
        await db.Database.ExecuteSqlRawAsync(
            """INSERT INTO "Users" ("Email", "CreatedAtUtc") VALUES ('anna@example.com', now())""", ct);

        await db.Database.MigrateAsync(ct);

        Assert.False((await db.Users.SingleAsync(ct)).ShowWelcomeTour);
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
