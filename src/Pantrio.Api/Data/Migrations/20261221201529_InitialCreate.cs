using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pantrio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261221201529_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuthSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuthSessions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuthSessions_ExpiresAt",
            table: "AuthSessions",
            column: "ExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_AuthSessions_TokenHash",
            table: "AuthSessions",
            column: "TokenHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuthSessions");
    }
}
