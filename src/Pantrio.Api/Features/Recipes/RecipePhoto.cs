namespace Pantrio.Api.Features.Recipes;

public sealed class RecipePhoto
{
    public Guid Id { get; set; }

    public required string ContentType { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int SizeBytes { get; set; }

    public required byte[] Data { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
