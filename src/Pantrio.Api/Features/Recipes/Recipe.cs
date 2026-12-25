namespace Pantrio.Api.Features.Recipes;

public sealed class Recipe
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public int? Rating { get; set; }

    public int? PrepTimeMinutes { get; set; }

    public int? CookTimeMinutes { get; set; }

    public int? Servings { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? CoverPhotoId { get; set; }

    public RecipePhoto? CoverPhoto { get; set; }

    public ICollection<RecipeTag> RecipeTags { get; set; } = [];

    public ICollection<RecipeIngredient> Ingredients { get; set; } = [];

    public ICollection<RecipeStep> Steps { get; set; } = [];
}
