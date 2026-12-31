using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261231062718_AddWelcomeTour : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ShowWelcomeTour",
            table: "Users",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ShowWelcomeTour",
            table: "Users");
    }
}
