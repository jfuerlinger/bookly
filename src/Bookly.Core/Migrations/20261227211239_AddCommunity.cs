using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Bookly.Core.Migrations;

/// <inheritdoc />
public partial class _20261227211239_AddCommunity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Latitude",
            table: "Users",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Longitude",
            table: "Users",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "Users",
            type: "character varying(40)",
            maxLength: 40,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NameKey",
            table: "Users",
            type: "character varying(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Place",
            table: "Users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsPublished",
            table: "Books",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "Blocks",
            columns: table => new
            {
                BlockerId = table.Column<int>(type: "integer", nullable: false),
                BlockedId = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Blocks", x => new { x.BlockerId, x.BlockedId });
                table.ForeignKey(
                    name: "FK_Blocks_Users_BlockedId",
                    column: x => x.BlockedId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Blocks_Users_BlockerId",
                    column: x => x.BlockerId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Friendships",
            columns: table => new
            {
                LowerId = table.Column<int>(type: "integer", nullable: false),
                HigherId = table.Column<int>(type: "integer", nullable: false),
                RequestedById = table.Column<int>(type: "integer", nullable: false),
                RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                AcceptedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Friendships", x => new { x.LowerId, x.HigherId });
                table.CheckConstraint("CK_Friendships_Order", "\"LowerId\" < \"HigherId\"");
                table.ForeignKey(
                    name: "FK_Friendships_Users_HigherId",
                    column: x => x.HigherId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Friendships_Users_LowerId",
                    column: x => x.LowerId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Messages",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SenderId = table.Column<int>(type: "integer", nullable: false),
                RecipientId = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                SentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReadAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Messages", x => x.Id);
                table.ForeignKey(
                    name: "FK_Messages_Users_RecipientId",
                    column: x => x.RecipientId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Messages_Users_SenderId",
                    column: x => x.SenderId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Users_NameKey",
            table: "Users",
            column: "NameKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Blocks_BlockedId",
            table: "Blocks",
            column: "BlockedId");

        migrationBuilder.CreateIndex(
            name: "IX_Friendships_HigherId",
            table: "Friendships",
            column: "HigherId");

        migrationBuilder.CreateIndex(
            name: "IX_Messages_RecipientId_ReadAtUtc",
            table: "Messages",
            columns: new[] { "RecipientId", "ReadAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Messages_SenderId_RecipientId_Id",
            table: "Messages",
            columns: new[] { "SenderId", "RecipientId", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Blocks");

        migrationBuilder.DropTable(
            name: "Friendships");

        migrationBuilder.DropTable(
            name: "Messages");

        migrationBuilder.DropIndex(
            name: "IX_Users_NameKey",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Latitude",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Longitude",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "NameKey",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Place",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "IsPublished",
            table: "Books");
    }
}
