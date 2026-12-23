using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;

namespace Pantrio.Api.Features.Ingredients;

public static class IngredientEndpoints
{
    private const int MaxNameLength = 100;

    public static IEndpointRouteBuilder MapIngredientEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var ingredients = endpoints.MapGroup("/ingredients");

        ingredients.MapGet("/", ListAsync)
            .WithSummary("List Ingredients")
            .WithDescription("Returns all Ingredients, including archived ones, for management.");

        ingredients.MapGet("/{id:guid}", GetAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve an Ingredient")
            .WithDescription("Returns the requested Ingredient, or 404 when it does not exist.");

        ingredients.MapPost("/", CreateAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Create an Ingredient")
            .WithDescription("Creates an Ingredient with a trimmed, case-insensitively unique name.");

        ingredients.MapPatch("/{id:guid}", RenameAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Rename an Ingredient")
            .WithDescription("Renames an Ingredient. The new name is trimmed and compared case-insensitively.");

        ingredients.MapPost("/{id:guid}/archive", ArchiveAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Archive an Ingredient")
            .WithDescription(
                "Hides an Ingredient from new Recipe and Inventory selection while retaining existing references.");

        ingredients.MapPost("/{id:guid}/restore", RestoreAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Restore an Ingredient")
            .WithDescription("Makes an archived Ingredient selectable again.");

        return endpoints;
    }

    private static async Task<Ok<List<IngredientResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var ingredients = await db.Ingredients
            .AsNoTracking()
            .Select(ingredient => new IngredientResponse(ingredient.Id, ingredient.Name, ingredient.Archived))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(ingredients);
    }

    private static async Task<Results<Ok<IngredientResponse>, ProblemHttpResult>> GetAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var ingredient = await db.Ingredients
            .AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new IngredientResponse(candidate.Id, candidate.Name, candidate.Archived))
            .SingleOrDefaultAsync(cancellationToken);

        return ingredient is null ? IngredientNotFound(id) : TypedResults.Ok(ingredient);
    }

    private static async Task<Results<Created<IngredientResponse>, ProblemHttpResult>> CreateAsync(
        [Required] IngredientRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var normalizedName = NormalizeName(request.Name);

        var ingredient = new Ingredient
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            NormalizedName = normalizedName,
        };

        db.Ingredients.Add(ingredient);
        await db.SaveChangesAsync(cancellationToken);

        var response = new IngredientResponse(ingredient.Id, ingredient.Name, ingredient.Archived);
        return TypedResults.Created($"/api/ingredients/{ingredient.Id}", response);
    }

    private static async Task<Results<Ok<IngredientResponse>, ProblemHttpResult>> RenameAsync(
        Guid id,
        [Required] IngredientRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var ingredient = await db.Ingredients.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (ingredient is null)
        {
            return IngredientNotFound(id);
        }

        ingredient.Name = request.Name;
        ingredient.NormalizedName = NormalizeName(request.Name);

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new IngredientResponse(ingredient.Id, ingredient.Name, ingredient.Archived));
    }

    private static Task<Results<Ok<IngredientResponse>, ProblemHttpResult>> ArchiveAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        SetArchivedAsync(id, archived: true, db, cancellationToken);

    private static Task<Results<Ok<IngredientResponse>, ProblemHttpResult>> RestoreAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        SetArchivedAsync(id, archived: false, db, cancellationToken);

    private static async Task<Results<Ok<IngredientResponse>, ProblemHttpResult>> SetArchivedAsync(
        Guid id,
        bool archived,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var ingredient = await db.Ingredients.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (ingredient is null)
        {
            return IngredientNotFound(id);
        }

        if (ingredient.Archived != archived)
        {
            ingredient.Archived = archived;
            await db.SaveChangesAsync(cancellationToken);
        }

        return TypedResults.Ok(new IngredientResponse(ingredient.Id, ingredient.Name, ingredient.Archived));
    }

    private static string NormalizeName(string name) => name.ToUpperInvariant();

    private static ProblemHttpResult IngredientNotFound(Guid id) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Ingredient not found",
            detail: $"Ingredient '{id}' was not found.");

    public sealed class IngredientRequest
    {
        private string _name = string.Empty;

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(MaxNameLength, ErrorMessage = "Name must be 100 characters or fewer.")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }
    }

    public sealed record IngredientResponse(Guid Id, string Name, bool Archived);
}
