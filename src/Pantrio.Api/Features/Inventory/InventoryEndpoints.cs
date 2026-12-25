using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Ingredients;

namespace Pantrio.Api.Features.Inventory;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var inventory = endpoints.MapGroup("/inventory");

        inventory.MapGet("/", ListAsync)
            .WithSummary("List Inventory items")
            .WithDescription("Returns all Inventory items with canonical quantities and expiration metadata.");

        inventory.MapGet("/{id:guid}", GetAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve an Inventory item")
            .WithDescription("Returns the requested Inventory item, or 404 when it does not exist.");

        inventory.MapPost("/", CreateAsync)
            .ProducesValidationProblem()
            .WithSummary("Add an Inventory item")
            .WithDescription(
                "Adds an Inventory item, merging its quantity into an existing matching item when possible.");

        inventory.MapPut("/{id:guid}", UpdateAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Replace an Inventory item")
            .WithDescription(
                "Replaces an Inventory item, merging it into another matching item when possible.");

        inventory.MapDelete("/{id:guid}", DeleteAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Delete an Inventory item")
            .WithDescription("Removes the requested Inventory item, or returns 404 when it does not exist.");

        return endpoints;
    }

    private static async Task<Ok<List<InventoryItemResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var items = await ProjectRows(db.InventoryItems.AsNoTracking())
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(items.Select(ToResponse).ToList());
    }

    private static async Task<Results<Ok<InventoryItemResponse>, ProblemHttpResult>> GetAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var item = await ProjectRows(
                db.InventoryItems.AsNoTracking().Where(candidate => candidate.Id == id))
            .SingleOrDefaultAsync(cancellationToken);

        return item is null ? InventoryItemNotFound(id) : TypedResults.Ok(ToResponse(item));
    }

    private static async Task<Results<Created<InventoryItemResponse>, Ok<InventoryItemResponse>, ValidationProblem>>
        CreateAsync(
            [Required] InventoryItemRequest request,
            AppDbContext db,
            CancellationToken cancellationToken)
    {
        var (input, errors) = await ValidateRequestAsync(request, db, cancellationToken);
        if (input is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var existing = await FindMatchAsync(db, input, excludingId: null, cancellationToken);
        if (existing is not null)
        {
            var combined = AddQuantities(existing.Quantity, input.Quantity);
            if (combined is null)
            {
                return QuantityTooLarge();
            }

            existing.Quantity = combined.Value;
            await db.SaveChangesAsync(cancellationToken);
            return TypedResults.Ok(ToResponse(existing, input.IngredientName));
        }

        var item = new InventoryItem
        {
            Id = Guid.NewGuid(),
            IngredientId = input.IngredientId,
            Quantity = input.Quantity,
            Unit = input.Unit,
            ExpirationDate = input.ExpirationDate,
            ExpirationKind = input.ExpirationKind,
        };
        db.InventoryItems.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return TypedResults.Created($"/api/inventory/{item.Id}", ToResponse(item, input.IngredientName));
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            existing = await FindMatchAsync(db, input, excludingId: null, cancellationToken);
            if (existing is null)
            {
                throw;
            }

            var combined = AddQuantities(existing.Quantity, input.Quantity);
            if (combined is null)
            {
                return QuantityTooLarge();
            }

            existing.Quantity = combined.Value;
            await db.SaveChangesAsync(cancellationToken);
            return TypedResults.Ok(ToResponse(existing, input.IngredientName));
        }
    }

    private static async Task<Results<Ok<InventoryItemResponse>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        [Required] InventoryItemRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var item = await db.InventoryItems.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (item is null)
        {
            return InventoryItemNotFound(id);
        }

        var (input, errors) = await ValidateRequestAsync(request, db, cancellationToken);
        if (input is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var match = await FindMatchAsync(db, input, excludingId: id, cancellationToken);
        if (match is not null)
        {
            var combined = AddQuantities(match.Quantity, input.Quantity);
            if (combined is null)
            {
                return QuantityTooLarge();
            }

            match.Quantity = combined.Value;
            db.InventoryItems.Remove(item);
            await db.SaveChangesAsync(cancellationToken);
            return TypedResults.Ok(ToResponse(match, input.IngredientName));
        }

        item.IngredientId = input.IngredientId;
        item.Quantity = input.Quantity;
        item.Unit = input.Unit;
        item.ExpirationDate = input.ExpirationDate;
        item.ExpirationKind = input.ExpirationKind;
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(ToResponse(item, input.IngredientName));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var item = await db.InventoryItems.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (item is null)
        {
            return InventoryItemNotFound(id);
        }

        db.InventoryItems.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<(ValidatedInventoryItem? Input, Dictionary<string, string[]> Errors)> ValidateRequestAsync(
        InventoryItemRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        Ingredient? ingredient = null;
        if (request.IngredientId is not { } ingredientId || ingredientId == Guid.Empty)
        {
            errors["ingredientId"] = ["Ingredient is required."];
        }
        else
        {
            ingredient = await db.Ingredients
                .AsNoTracking()
                .SingleOrDefaultAsync(candidate => candidate.Id == ingredientId, cancellationToken);
            if (ingredient is null)
            {
                errors["ingredientId"] = ["Ingredient was not found."];
            }
            else if (ingredient.Archived)
            {
                errors["ingredientId"] = ["Archived ingredients cannot be used in new inventory items."];
            }
        }

        decimal? requestedQuantity = null;
        if (QuantityUnits.TryParseQuantity(request.Quantity, out var parsedQuantity))
        {
            requestedQuantity = parsedQuantity;
        }
        else
        {
            errors["quantity"] = ["Quantity must be a positive decimal with at most six decimal places."];
        }

        var unitValid = QuantityUnits.TryGetConversion(request.Unit, out var canonicalUnit, out var factor);
        if (!unitValid)
        {
            errors["unit"] = [
                $"Unit must be one of: {string.Join(", ", QuantityUnits.SupportedUnits)}.",
            ];
        }

        decimal canonicalQuantity = 0;
        if (requestedQuantity is { } quantity && unitValid)
        {
            canonicalQuantity = quantity * factor;
            if (canonicalQuantity > QuantityUnits.MaxCanonicalQuantity)
            {
                errors["quantity"] = ["Quantity is too large."];
            }
        }

        DateOnly? expirationDate = null;
        if (request.ExpirationDate is not null)
        {
            if (DateOnly.TryParseExact(
                    request.ExpirationDate,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedDate))
            {
                expirationDate = parsedDate;
            }
            else
            {
                errors["expirationDate"] = ["Expiration date must be a valid date in YYYY-MM-DD format."];
            }
        }

        string? expirationKind = null;
        if (request.ExpirationKind is not null)
        {
            if (InventoryUnits.IsExpirationKind(request.ExpirationKind))
            {
                expirationKind = request.ExpirationKind;
            }
            else
            {
                errors["expirationKind"] = ["Expiration kind must be useBy, bestBefore, or unknown."];
            }
        }

        if (request.ExpirationDate is not null && request.ExpirationKind is null)
        {
            errors["expirationKind"] = ["Expiration kind is required when an expiration date is present."];
        }
        else if (request.ExpirationDate is null && request.ExpirationKind is not null)
        {
            errors["expirationKind"] = ["Expiration kind must be omitted when no expiration date is present."];
        }

        if (errors.Count > 0 || ingredient is null)
        {
            return (null, errors);
        }

        return (new ValidatedInventoryItem(
            ingredient.Id,
            ingredient.Name,
            canonicalQuantity,
            canonicalUnit,
            expirationDate,
            expirationKind), errors);
    }

    private static Task<InventoryItem?> FindMatchAsync(
        AppDbContext db,
        ValidatedInventoryItem input,
        Guid? excludingId,
        CancellationToken cancellationToken)
    {
        var query = db.InventoryItems.Where(candidate =>
            candidate.IngredientId == input.IngredientId &&
            candidate.Unit == input.Unit &&
            candidate.ExpirationDate == input.ExpirationDate &&
            candidate.ExpirationKind == input.ExpirationKind);

        if (excludingId is { } id)
        {
            query = query.Where(candidate => candidate.Id != id);
        }

        return query.SingleOrDefaultAsync(cancellationToken);
    }

    private static decimal? AddQuantities(decimal current, decimal addition)
    {
        var sum = current + addition;
        return sum > QuantityUnits.MaxCanonicalQuantity ? null : sum;
    }

    private static IQueryable<InventoryRow> ProjectRows(IQueryable<InventoryItem> query) =>
        query.Select(item => new InventoryRow(
            item.Id,
            item.IngredientId,
            item.Ingredient.Name,
            item.Quantity,
            item.Unit,
            item.ExpirationDate,
            item.ExpirationKind));

    private static InventoryItemResponse ToResponse(InventoryRow row) =>
        new(
            row.Id,
            row.IngredientId,
            row.IngredientName,
            QuantityUnits.FormatQuantity(row.Quantity),
            row.Unit,
            row.ExpirationDate,
            row.ExpirationKind);

    private static InventoryItemResponse ToResponse(InventoryItem item, string ingredientName) =>
        ToResponse(new InventoryRow(
            item.Id,
            item.IngredientId,
            ingredientName,
            item.Quantity,
            item.Unit,
            item.ExpirationDate,
            item.ExpirationKind));

    private static ValidationProblem InvalidRequestBody() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["body"] = ["A request body is required."],
        });

    private static ValidationProblem QuantityTooLarge() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["quantity"] = ["Combined quantity is too large."],
        });

    private static ProblemHttpResult InventoryItemNotFound(Guid id) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Inventory item not found",
            detail: $"Inventory item '{id}' was not found.");

    private sealed record InventoryRow(
        Guid Id,
        Guid IngredientId,
        string IngredientName,
        decimal Quantity,
        string Unit,
        DateOnly? ExpirationDate,
        string? ExpirationKind);

    private sealed record ValidatedInventoryItem(
        Guid IngredientId,
        string IngredientName,
        decimal Quantity,
        string Unit,
        DateOnly? ExpirationDate,
        string? ExpirationKind);

    public sealed class InventoryItemRequest
    {
        public Guid? IngredientId { get; set; }

        public string? Quantity { get; set; }

        public string? Unit { get; set; }

        public string? ExpirationDate { get; set; }

        public string? ExpirationKind { get; set; }
    }

    public sealed record InventoryItemResponse(
        Guid Id,
        Guid IngredientId,
        string IngredientName,
        string Quantity,
        string Unit,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? ExpirationDate,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ExpirationKind);
}
