namespace Pantrio.Api.Features.Recipes;

public sealed class Recipe
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public ICollection<RecipeTag> RecipeTags { get; set; } = [];
}
