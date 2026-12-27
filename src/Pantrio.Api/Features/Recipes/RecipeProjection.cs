using System.Globalization;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Tags;

namespace Pantrio.Api.Features.Recipes;

internal static class RecipeProjection
{
    internal static IQueryable<RecipeRow> ProjectRows(IQueryable<Recipe> query) =>
        query.Select(recipe => new RecipeRow(
            recipe.Id,
            recipe.Title,
            recipe.Rating,
            recipe.PrepTimeMinutes,
            recipe.CookTimeMinutes,
            recipe.Servings,
            recipe.Notes,
            recipe.CreatedAt,
            recipe.UpdatedAt,
            recipe.CoverPhotoId,
            recipe.RecipeTags
                .OrderBy(recipeTag => recipeTag.Tag.Name)
                .Select(recipeTag => new RecipeTagRow(recipeTag.Tag.Id, recipeTag.Tag.Name))
                .ToList(),
            recipe.Ingredients
                .OrderBy(ingredient => ingredient.Position)
                .Select(ingredient => new RecipeIngredientRow(
                    ingredient.Id,
                    ingredient.Position,
                    ingredient.IngredientId,
                    ingredient.Ingredient.Name,
                    ingredient.Quantity,
                    ingredient.Unit,
                    ingredient.Note))
                .ToList(),
            recipe.Steps
                .OrderBy(step => step.Position)
                .Select(step => new RecipeStepRow(step.Id, step.Position, step.Instruction, step.PhotoId))
                .ToList()));

    internal static RecipeEndpoints.RecipeResponse ToResponse(RecipeRow row) =>
        new(
            row.Id,
            row.Title,
            row.Rating,
            row.PrepTimeMinutes,
            row.CookTimeMinutes,
            row.Servings,
            row.Notes,
            row.Tags.Select(tag => new TagEndpoints.TagResponse(tag.Id, tag.Name)).ToList(),
            row.CoverPhotoId,
            row.CoverPhotoId is null ? null : $"/api/recipes/{row.Id}/cover",
            row.Ingredients
                .Select(ingredient => new RecipeEndpoints.RecipeIngredientResponse(
                    ingredient.Id,
                    ingredient.Position,
                    ingredient.IngredientId,
                    ingredient.IngredientName,
                    QuantityUnits.FormatQuantity(ingredient.Quantity),
                    ingredient.Unit,
                    ingredient.Note))
                .ToList(),
            row.Steps
                .Select(step => new RecipeEndpoints.RecipeStepResponse(
                    step.Id,
                    step.Position,
                    step.Instruction,
                    step.PhotoId,
                    step.PhotoId is null ? null : $"/api/recipes/{row.Id}/steps/{step.Id}/photo"))
                .ToList(),
            FormatTimestamp(row.CreatedAt),
            FormatTimestamp(row.UpdatedAt));

    private static string FormatTimestamp(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    internal sealed record RecipeRow(
        Guid Id,
        string Title,
        int? Rating,
        int? PrepTimeMinutes,
        int? CookTimeMinutes,
        int? Servings,
        string? Notes,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        Guid? CoverPhotoId,
        List<RecipeTagRow> Tags,
        List<RecipeIngredientRow> Ingredients,
        List<RecipeStepRow> Steps);

    internal sealed record RecipeTagRow(Guid Id, string Name);

    internal sealed record RecipeIngredientRow(
        Guid Id,
        int Position,
        Guid IngredientId,
        string IngredientName,
        decimal Quantity,
        string Unit,
        string? Note);

    internal sealed record RecipeStepRow(Guid Id, int Position, string Instruction, Guid? PhotoId);
}
