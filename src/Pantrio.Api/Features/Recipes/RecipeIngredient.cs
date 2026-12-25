using Pantrio.Api.Features.Ingredients;

namespace Pantrio.Api.Features.Recipes;

public sealed class RecipeIngredient
{
    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public Recipe Recipe { get; set; } = null!;

    public Guid IngredientId { get; set; }

    public Ingredient Ingredient { get; set; } = null!;

    public decimal Quantity { get; set; }

    public required string Unit { get; set; }

    public string? Note { get; set; }

    public int Position { get; set; }
}
