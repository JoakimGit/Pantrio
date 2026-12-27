using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Recipes;

namespace Pantrio.Api.Features.Cookable;

internal static class CookableMatcher
{
    internal static Dictionary<Guid, Dictionary<string, decimal>> AggregateInventory(
        IReadOnlyList<InventoryQuantity> items)
    {
        var aggregated = new Dictionary<Guid, Dictionary<string, decimal>>();
        foreach (var item in items)
        {
            if (!aggregated.TryGetValue(item.IngredientId, out var byUnit))
            {
                byUnit = new Dictionary<string, decimal>(StringComparer.Ordinal);
                aggregated[item.IngredientId] = byUnit;
            }

            AddQuantity(byUnit, item.Quantity, item.Unit);
        }

        return aggregated;
    }

    internal static IReadOnlyList<MissingIngredient> FindMissing(
        IReadOnlyList<RecipeProjection.RecipeIngredientRow> lines,
        Dictionary<Guid, Dictionary<string, decimal>> inventory)
    {
        var requiredByIngredient = new Dictionary<Guid, RequiredIngredient>();
        foreach (var line in lines)
        {
            if (!requiredByIngredient.TryGetValue(line.IngredientId, out var required))
            {
                required = new RequiredIngredient(
                    line.IngredientName,
                    new Dictionary<string, decimal>(StringComparer.Ordinal));
                requiredByIngredient[line.IngredientId] = required;
            }

            AddQuantity(required.ByUnit, line.Quantity, line.Unit);
        }

        var missing = new List<MissingIngredient>();
        foreach (var (ingredientId, required) in requiredByIngredient)
        {
            inventory.TryGetValue(ingredientId, out var availableByUnit);
            var shortfalls = new List<Shortfall>();
            foreach (var (unit, requiredQuantity) in required.ByUnit)
            {
                var available = availableByUnit?.GetValueOrDefault(unit) ?? 0m;
                if (available < requiredQuantity)
                {
                    shortfalls.Add(new Shortfall(requiredQuantity - available, unit));
                }
            }

            if (shortfalls.Count == 0)
            {
                continue;
            }

            shortfalls.Sort((left, right) => StringComparer.Ordinal.Compare(left.Unit, right.Unit));
            missing.Add(new MissingIngredient(ingredientId, required.Name, shortfalls));
        }

        missing.Sort(CompareMissingIngredients);
        return missing;
    }

    private static void AddQuantity(Dictionary<string, decimal> byUnit, decimal quantity, string unit)
    {
        if (QuantityUnits.TryGetConversion(unit, out var canonicalUnit, out var factor))
        {
            unit = canonicalUnit;
            quantity *= factor;
        }

        byUnit[unit] = byUnit.GetValueOrDefault(unit) + quantity;
    }

    private static int CompareMissingIngredients(MissingIngredient left, MissingIngredient right)
    {
        var byName = StringComparer.OrdinalIgnoreCase.Compare(left.IngredientName, right.IngredientName);
        return byName != 0 ? byName : left.IngredientId.CompareTo(right.IngredientId);
    }

    private sealed record RequiredIngredient(
        string Name,
        Dictionary<string, decimal> ByUnit);
}

internal sealed record InventoryQuantity(Guid IngredientId, decimal Quantity, string Unit);

internal sealed record MissingIngredient(
    Guid IngredientId,
    string IngredientName,
    IReadOnlyList<Shortfall> Shortfalls);

internal sealed record Shortfall(decimal Quantity, string Unit);
