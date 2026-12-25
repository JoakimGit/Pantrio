using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pantrio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225204414_AddRecipePhotos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "PhotoId",
            table: "RecipeSteps",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CoverPhotoId",
            table: "Recipes",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "RecipePhotos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Width = table.Column<int>(type: "int", nullable: false),
                Height = table.Column<int>(type: "int", nullable: false),
                SizeBytes = table.Column<int>(type: "int", nullable: false),
                Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipePhotos", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSteps_PhotoId",
            table: "RecipeSteps",
            column: "PhotoId");

        migrationBuilder.CreateIndex(
            name: "IX_Recipes_CoverPhotoId",
            table: "Recipes",
            column: "CoverPhotoId");

        migrationBuilder.AddForeignKey(
            name: "FK_Recipes_RecipePhotos_CoverPhotoId",
            table: "Recipes",
            column: "CoverPhotoId",
            principalTable: "RecipePhotos",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_RecipeSteps_RecipePhotos_PhotoId",
            table: "RecipeSteps",
            column: "PhotoId",
            principalTable: "RecipePhotos",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Recipes_RecipePhotos_CoverPhotoId",
            table: "Recipes");

        migrationBuilder.DropForeignKey(
            name: "FK_RecipeSteps_RecipePhotos_PhotoId",
            table: "RecipeSteps");

        migrationBuilder.DropTable(
            name: "RecipePhotos");

        migrationBuilder.DropIndex(
            name: "IX_RecipeSteps_PhotoId",
            table: "RecipeSteps");

        migrationBuilder.DropIndex(
            name: "IX_Recipes_CoverPhotoId",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "PhotoId",
            table: "RecipeSteps");

        migrationBuilder.DropColumn(
            name: "CoverPhotoId",
            table: "Recipes");
    }
}
