using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261231112721_AddGenres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string[]>(
            name: "Genres",
            table: "Books",
            type: "character varying(20)[]",
            nullable: false,
            defaultValue: new string[0]);

        migrationBuilder.AddColumn<DateTime>(
            name: "GenresRetryAtUtc",
            table: "Books",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Genres",
            table: "Books");

        migrationBuilder.DropColumn(
            name: "GenresRetryAtUtc",
            table: "Books");
    }
}
