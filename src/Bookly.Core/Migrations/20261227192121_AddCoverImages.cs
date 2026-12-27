using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261227192121_AddCoverImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "CoverRetryAtUtc",
            table: "Books",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CoverImages",
            columns: table => new
            {
                BookId = table.Column<int>(type: "integer", nullable: false),
                SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                ContentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CoverImages", x => x.BookId);
                table.ForeignKey(
                    name: "FK_CoverImages_Books_BookId",
                    column: x => x.BookId,
                    principalTable: "Books",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CoverImages");

        migrationBuilder.DropColumn(
            name: "CoverRetryAtUtc",
            table: "Books");
    }
}
