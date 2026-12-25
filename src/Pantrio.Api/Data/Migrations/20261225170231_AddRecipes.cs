using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pantrio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225170231_AddRecipes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Title",
            table: "Recipes",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)");

        migrationBuilder.AddColumn<int>(
            name: "CookTimeMinutes",
            table: "Recipes",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            table: "Recipes",
            type: "datetimeoffset",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.AddColumn<string>(
            name: "Notes",
            table: "Recipes",
            type: "nvarchar(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PrepTimeMinutes",
            table: "Recipes",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Rating",
            table: "Recipes",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Servings",
            table: "Recipes",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UpdatedAt",
            table: "Recipes",
            type: "datetimeoffset",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.CreateTable(
            name: "RecipeIngredients",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecipeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IngredientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeIngredients", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecipeIngredients_Ingredients_IngredientId",
                    column: x => x.IngredientId,
                    principalTable: "Ingredients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RecipeIngredients_Recipes_RecipeId",
                    column: x => x.RecipeId,
                    principalTable: "Recipes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RecipeSteps",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecipeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                Instruction = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecipeSteps_Recipes_RecipeId",
                    column: x => x.RecipeId,
                    principalTable: "Recipes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeIngredients_IngredientId",
            table: "RecipeIngredients",
            column: "IngredientId");

        migrationBuilder.CreateIndex(
            name: "IX_RecipeIngredients_RecipeId_Position",
            table: "RecipeIngredients",
            columns: new[] { "RecipeId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSteps_RecipeId_Position",
            table: "RecipeSteps",
            columns: new[] { "RecipeId", "Position" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RecipeIngredients");

        migrationBuilder.DropTable(
            name: "RecipeSteps");

        migrationBuilder.DropColumn(
            name: "CookTimeMinutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "Notes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "PrepTimeMinutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "Rating",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "Servings",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "UpdatedAt",
            table: "Recipes");

        migrationBuilder.AlterColumn<string>(
            name: "Title",
            table: "Recipes",
            type: "nvarchar(max)",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200);
    }
}
