namespace Pantrio.Api.Features.Recipes;

public sealed class RecipeStep
{
    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public Recipe Recipe { get; set; } = null!;

    public int Position { get; set; }

    public required string Instruction { get; set; }

    public Guid? PhotoId { get; set; }

    public RecipePhoto? Photo { get; set; }
}
