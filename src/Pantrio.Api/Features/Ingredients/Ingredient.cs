namespace Pantrio.Api.Features.Ingredients;

public sealed class Ingredient
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public bool Archived { get; set; }
}
