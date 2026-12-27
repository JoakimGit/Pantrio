using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Recipes;

namespace Pantrio.Api.Features.Cookable;

public static class CookableEndpoints
{
    private const int MaxMissingIngredients = 4;

    public static IEndpointRouteBuilder MapCookableEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("/recipes")
            .MapGet("/cookable", ListAsync)
            .WithSummary("List cookable Recipes")
            .WithDescription(
                $"Evaluates every Recipe independently against the full current Inventory and returns Recipes " +
                $"missing at most {MaxMissingIngredients} unique Ingredients, ranked by fewest missing unique Ingredients.");

        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<CookableRecipeResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var recipes = await RecipeProjection.ProjectRows(db.Recipes.AsNoTracking()).ToListAsync(cancellationToken);
        var inventoryRows = await db.InventoryItems
            .AsNoTracking()
            .Select(item => new InventoryQuantity(item.IngredientId, item.Quantity, item.Unit))
            .ToListAsync(cancellationToken);
        var inventory = CookableMatcher.AggregateInventory(inventoryRows);

        var entries = recipes
            .Select(row =>
            {
                var missing = CookableMatcher.FindMissing(row.Ingredients, inventory);
                return new CookableRecipeResponse(
                    RecipeProjection.ToResponse(row),
                    missing.Count == 0,
                    missing
                        .Select(ingredient => new MissingIngredientResponse(
                            ingredient.IngredientId,
                            ingredient.IngredientName,
                            ingredient.Shortfalls
                                .Select(shortfall => new ShortfallResponse(
                                    QuantityUnits.FormatQuantity(shortfall.Quantity),
                                    shortfall.Unit))
                                .ToList()))
                        .ToList());
            })
            .Where(entry => entry.MissingIngredients.Count <= MaxMissingIngredients)
            .ToList();

        entries.Sort(CompareEntries);
        return TypedResults.Ok<IReadOnlyList<CookableRecipeResponse>>(entries);
    }

    private static int CompareEntries(CookableRecipeResponse left, CookableRecipeResponse right)
    {
        var byMissingCount = left.MissingIngredients.Count.CompareTo(right.MissingIngredients.Count);
        if (byMissingCount != 0)
        {
            return byMissingCount;
        }

        var byTitle = StringComparer.OrdinalIgnoreCase.Compare(left.Recipe.Title, right.Recipe.Title);
        return byTitle != 0 ? byTitle : left.Recipe.Id.CompareTo(right.Recipe.Id);
    }

    public sealed record CookableRecipeResponse(
        RecipeEndpoints.RecipeResponse Recipe,
        bool CanCookNow,
        IReadOnlyList<MissingIngredientResponse> MissingIngredients);

    public sealed record MissingIngredientResponse(
        Guid IngredientId,
        string IngredientName,
        IReadOnlyList<ShortfallResponse> Shortfalls);

    public sealed record ShortfallResponse(string Quantity, string Unit);
}
