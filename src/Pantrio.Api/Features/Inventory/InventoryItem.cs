using Pantrio.Api.Features.Ingredients;

namespace Pantrio.Api.Features.Inventory;

public sealed class InventoryItem
{
    public Guid Id { get; set; }

    public Guid IngredientId { get; set; }

    public Ingredient Ingredient { get; set; } = null!;

    public decimal Quantity { get; set; }

    public required string Unit { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? ExpirationKind { get; set; }
}
