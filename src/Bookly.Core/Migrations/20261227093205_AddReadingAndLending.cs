using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261227093205_AddReadingAndLending : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "NormalizedIsbn",
            table: "Books",
            type: "character varying(13)",
            maxLength: 13,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(13)",
            oldMaxLength: 13);

        // The CLI used to store a random placeholder for books without an ISBN
        migrationBuilder.Sql("""UPDATE "Books" SET "NormalizedIsbn" = NULL WHERE "NormalizedIsbn" LIKE 'MANUAL%';""");

        migrationBuilder.AddColumn<DateOnly>(
            name: "FinishedOn",
            table: "Books",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "LentOn",
            table: "Books",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LentTo",
            table: "Books",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Notes",
            table: "Books",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Rating",
            table: "Books",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "StartedOn",
            table: "Books",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Status",
            table: "Books",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Unread");

        migrationBuilder.CreateIndex(
            name: "IX_Books_Status",
            table: "Books",
            column: "Status");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Books_Rating",
            table: "Books",
            sql: "\"Rating\" BETWEEN 1 AND 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Books_Status",
            table: "Books");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Books_Rating",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "FinishedOn",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "LentOn",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "LentTo",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "Notes",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "Rating",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "StartedOn",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "Books");

        migrationBuilder.Sql("""UPDATE "Books" SET "NormalizedIsbn" = 'MANUAL' || "Id" WHERE "NormalizedIsbn" IS NULL;""");

        migrationBuilder.AlterColumn<string>(
            name: "NormalizedIsbn",
            table: "Books",
            type: "character varying(13)",
            maxLength: 13,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(13)",
            oldMaxLength: 13,
            oldNullable: true);
    }
}
