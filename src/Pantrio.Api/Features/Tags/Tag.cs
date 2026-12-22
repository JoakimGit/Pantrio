using Pantrio.Api.Features.Recipes;

namespace Pantrio.Api.Features.Tags;

public sealed class Tag
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public ICollection<RecipeTag> RecipeTags { get; set; } = [];
}
