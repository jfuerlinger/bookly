using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261227210200_AddUsers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Books_NormalizedIsbn",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Books_Status",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Books_Title",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Authors_Name",
            table: "Authors");

        migrationBuilder.AddColumn<int>(
            name: "OwnerId",
            table: "Books",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "OwnerId",
            table: "Authors",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        // Existing books go to a user without an address; the API assigns the owner at startup
        migrationBuilder.Sql("""
            INSERT INTO "Users" ("CreatedAtUtc")
            SELECT now() WHERE EXISTS (SELECT 1 FROM "Books") OR EXISTS (SELECT 1 FROM "Authors");
            UPDATE "Books" SET "OwnerId" = (SELECT "Id" FROM "Users");
            UPDATE "Authors" SET "OwnerId" = (SELECT "Id" FROM "Users");
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Books_OwnerId_NormalizedIsbn",
            table: "Books",
            columns: new[] { "OwnerId", "NormalizedIsbn" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Books_OwnerId_Status",
            table: "Books",
            columns: new[] { "OwnerId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Books_OwnerId_Title",
            table: "Books",
            columns: new[] { "OwnerId", "Title" });

        migrationBuilder.CreateIndex(
            name: "IX_Authors_OwnerId_Name",
            table: "Authors",
            columns: new[] { "OwnerId", "Name" });

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Authors_Users_OwnerId",
            table: "Authors",
            column: "OwnerId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Books_Users_OwnerId",
            table: "Books",
            column: "OwnerId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Authors_Users_OwnerId",
            table: "Authors");

        migrationBuilder.DropForeignKey(
            name: "FK_Books_Users_OwnerId",
            table: "Books");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropIndex(
            name: "IX_Books_OwnerId_NormalizedIsbn",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Books_OwnerId_Status",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Books_OwnerId_Title",
            table: "Books");

        migrationBuilder.DropIndex(
            name: "IX_Authors_OwnerId_Name",
            table: "Authors");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Authors");

        migrationBuilder.CreateIndex(
            name: "IX_Books_NormalizedIsbn",
            table: "Books",
            column: "NormalizedIsbn",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Books_Status",
            table: "Books",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Books_Title",
            table: "Books",
            column: "Title");

        migrationBuilder.CreateIndex(
            name: "IX_Authors_Name",
            table: "Authors",
            column: "Name");
    }
}
