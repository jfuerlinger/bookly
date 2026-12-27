using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261227194211_RetryMissingCovers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Amazon is a new cover source, so books without a hit are asked for again right away.
        migrationBuilder.Sql("""UPDATE "Books" SET "CoverRetryAtUtc" = NULL WHERE "CoverRetryAtUtc" IS NOT NULL""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
