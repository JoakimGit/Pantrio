using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Tags;

namespace Pantrio.Api.Features.Recipes;

public static class RecipeEndpoints
{
    private const int MaxTitleLength = 200;
    private const int MaxNotesLength = 4000;
    private const int MaxIngredientNoteLength = 500;
    private static readonly IReadOnlyDictionary<string, IFormFile> EmptyFiles =
        new Dictionary<string, IFormFile>();

    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var recipes = endpoints.MapGroup("/recipes");

        recipes.MapGet("/", ListAsync)
            .WithSummary("List Recipes")
            .WithDescription("Returns all Recipes as full resources.");

        recipes.MapGet("/{id:guid}", GetAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve a Recipe")
            .WithDescription("Returns the requested Recipe, or 404 when it does not exist.");

        recipes.MapPost("/", CreateAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithSummary("Create a Recipe")
            .WithDescription("Creates a Recipe from the multipart recipe JSON part and optional media parts.");

        recipes.MapPut("/{id:guid}", UpdateAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithSummary("Replace a Recipe")
            .WithDescription(
                "Replaces a Recipe's details, tags, ingredient lines, steps, and owned media.");

        recipes.MapDelete("/{id:guid}", DeleteAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Delete a Recipe")
            .WithDescription("Deletes the requested Recipe and its owned photos, or returns 404 when it does not exist.");

        recipes.MapGet("/{id:guid}/cover", GetCoverPhotoAsync)
            .Produces<byte[]>(StatusCodes.Status200OK, "image/webp")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve a Recipe cover photo")
            .WithDescription("Streams the Recipe's normalized cover photo when present.");

        recipes.MapGet("/{id:guid}/steps/{stepId:guid}/photo", GetStepPhotoAsync)
            .Produces<byte[]>(StatusCodes.Status200OK, "image/webp")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve a Recipe step photo")
            .WithDescription("Streams the step's normalized photo when present.");

        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<RecipeResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var rows = await ProjectRows(db.Recipes.AsNoTracking()).ToListAsync(cancellationToken);
        return TypedResults.Ok<IReadOnlyList<RecipeResponse>>(rows.Select(ToResponse).ToList());
    }

    private static async Task<Results<Ok<RecipeResponse>, ProblemHttpResult>> GetAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var row = await ProjectRows(db.Recipes.AsNoTracking().Where(recipe => recipe.Id == id))
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? RecipeNotFound(id) : TypedResults.Ok(ToResponse(row));
    }

    private static async Task<Results<Created<RecipeResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        HttpRequest request,
        AppDbContext db,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var read = await ReadMultipartRecipeAsync(request, cancellationToken);
        if (read.ValidationError is not null)
        {
            return read.ValidationError;
        }

        if (read.ProblemError is not null)
        {
            return read.ProblemError;
        }

        var (input, errors) = await ValidateRequestAsync(
            read.Request,
            existing: null,
            read.Files,
            db,
            cancellationToken);
        if (input is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var now = timeProvider.GetUtcNow();
        var (media, mediaError) = await ProcessMediaAsync(input, now, cancellationToken);
        if (mediaError is not null)
        {
            return mediaError;
        }

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            Title = input.Title,
            Rating = input.Rating,
            PrepTimeMinutes = input.PrepTimeMinutes,
            CookTimeMinutes = input.CookTimeMinutes,
            Servings = input.Servings,
            Notes = input.Notes,
            CreatedAt = now,
            UpdatedAt = now,
        };

        if (media!.CoverPhoto is not null)
        {
            db.RecipePhotos.Add(media.CoverPhoto);
            recipe.CoverPhoto = media.CoverPhoto;
            recipe.CoverPhotoId = media.CoverPhoto.Id;
        }

        foreach (var tagId in input.TagIds)
        {
            recipe.RecipeTags.Add(new RecipeTag { RecipeId = recipe.Id, TagId = tagId });
        }

        AddIngredientLines(recipe, input.Ingredients);

        for (var index = 0; index < input.Steps.Count; index++)
        {
            var step = input.Steps[index];
            var recipeStep = new RecipeStep
            {
                Id = Guid.NewGuid(),
                RecipeId = recipe.Id,
                Position = index + 1,
                Instruction = step.Instruction,
            };
            if (media.StepPhotos.TryGetValue(index, out var stepPhoto))
            {
                db.RecipePhotos.Add(stepPhoto);
                recipeStep.Photo = stepPhoto;
                recipeStep.PhotoId = stepPhoto.Id;
            }

            recipe.Steps.Add(recipeStep);
        }

        db.Recipes.Add(recipe);
        await db.SaveChangesAsync(cancellationToken);

        var response = await LoadResponseAsync(db, recipe.Id, cancellationToken);
        return TypedResults.Created($"/api/recipes/{recipe.Id}", response!);
    }

    private static async Task<Results<Ok<RecipeResponse>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        HttpRequest request,
        AppDbContext db,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        RecipeReadResult read;
        if (request.HasFormContentType)
        {
            read = await ReadMultipartRecipeAsync(request, cancellationToken);
        }
        else
        {
            read = await ReadJsonRecipeAsync(request, cancellationToken);
        }

        if (read.ValidationError is not null)
        {
            return read.ValidationError;
        }

        if (read.ProblemError is not null)
        {
            return read.ProblemError;
        }

        var recipe = await db.Recipes
            .Include(candidate => candidate.RecipeTags)
            .Include(candidate => candidate.Ingredients)
            .Include(candidate => candidate.CoverPhoto)
            .Include(candidate => candidate.Steps)
                .ThenInclude(step => step.Photo)
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (recipe is null)
        {
            return RecipeNotFound(id);
        }

        var (input, errors) = await ValidateRequestAsync(
            read.Request,
            recipe,
            read.Files,
            db,
            cancellationToken);
        if (input is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var now = timeProvider.GetUtcNow();
        var (media, mediaError) = await ProcessMediaAsync(input, now, cancellationToken);
        if (mediaError is not null)
        {
            return mediaError;
        }

        recipe.Title = input.Title;
        recipe.Rating = input.Rating;
        recipe.PrepTimeMinutes = input.PrepTimeMinutes;
        recipe.CookTimeMinutes = input.CookTimeMinutes;
        recipe.Servings = input.Servings;
        recipe.Notes = input.Notes;
        recipe.UpdatedAt = now;

        var requestedTagIds = input.TagIds.ToHashSet();
        foreach (var recipeTag in recipe.RecipeTags.Where(tag => !requestedTagIds.Contains(tag.TagId)).ToList())
        {
            recipe.RecipeTags.Remove(recipeTag);
        }

        foreach (var tagId in input.TagIds.Where(tagId => recipe.RecipeTags.All(tag => tag.TagId != tagId)))
        {
            db.RecipeTags.Add(new RecipeTag { RecipeId = recipe.Id, TagId = tagId });
        }

        db.RecipeIngredients.RemoveRange(recipe.Ingredients);
        recipe.Ingredients.Clear();
        AddIngredientLines(recipe, input.Ingredients, db);

        if (media!.CoverPhoto is not null)
        {
            if (recipe.CoverPhoto is not null)
            {
                db.RecipePhotos.Remove(recipe.CoverPhoto);
            }

            db.RecipePhotos.Add(media.CoverPhoto);
            recipe.CoverPhoto = media.CoverPhoto;
            recipe.CoverPhotoId = media.CoverPhoto.Id;
        }
        else if (input.CoverPhotoId is null && recipe.CoverPhoto is not null)
        {
            db.RecipePhotos.Remove(recipe.CoverPhoto);
            recipe.CoverPhoto = null;
            recipe.CoverPhotoId = null;
        }

        var existingSteps = recipe.Steps.ToDictionary(step => step.Id);
        var retainedStepIds = new HashSet<Guid>();
        for (var index = 0; index < input.Steps.Count; index++)
        {
            var step = input.Steps[index];
            media.StepPhotos.TryGetValue(index, out var uploadedPhoto);
            if (step.Id is { } stepId && existingSteps.TryGetValue(stepId, out var existingStep))
            {
                existingStep.Position = index + 1;
                existingStep.Instruction = step.Instruction;
                retainedStepIds.Add(stepId);
                ApplyStepPhoto(db, existingStep, step.PhotoId, uploadedPhoto);
                continue;
            }

            var newStep = new RecipeStep
            {
                Id = Guid.NewGuid(),
                RecipeId = recipe.Id,
                Position = index + 1,
                Instruction = step.Instruction,
            };
            if (uploadedPhoto is not null)
            {
                db.RecipePhotos.Add(uploadedPhoto);
                newStep.Photo = uploadedPhoto;
                newStep.PhotoId = uploadedPhoto.Id;
            }

            db.RecipeSteps.Add(newStep);
        }

        foreach (var removedStep in existingSteps.Values.Where(step => !retainedStepIds.Contains(step.Id)).ToList())
        {
            if (removedStep.Photo is not null)
            {
                db.RecipePhotos.Remove(removedStep.Photo);
                removedStep.Photo = null;
                removedStep.PhotoId = null;
            }

            recipe.Steps.Remove(removedStep);
            db.RecipeSteps.Remove(removedStep);
        }

        await db.SaveChangesAsync(cancellationToken);

        var response = await LoadResponseAsync(db, recipe.Id, cancellationToken);
        return TypedResults.Ok(response!);
    }

    private static void ApplyStepPhoto(
        AppDbContext db,
        RecipeStep step,
        Guid? requestedPhotoId,
        RecipePhoto? uploadedPhoto)
    {
        if (uploadedPhoto is not null)
        {
            if (step.Photo is not null)
            {
                db.RecipePhotos.Remove(step.Photo);
            }

            db.RecipePhotos.Add(uploadedPhoto);
            step.Photo = uploadedPhoto;
            step.PhotoId = uploadedPhoto.Id;
            return;
        }

        if (requestedPhotoId is null && step.Photo is not null)
        {
            db.RecipePhotos.Remove(step.Photo);
            step.Photo = null;
            step.PhotoId = null;
        }
    }

    private static void AddIngredientLines(
        Recipe recipe,
        IReadOnlyList<ValidatedIngredientLine> lines,
        AppDbContext? db = null)
    {
        foreach (var line in lines)
        {
            var recipeIngredient = new RecipeIngredient
            {
                Id = Guid.NewGuid(),
                RecipeId = recipe.Id,
                IngredientId = line.IngredientId,
                Quantity = line.Quantity,
                Unit = line.Unit,
                Note = line.Note,
                Position = line.Position,
            };
            if (db is null)
            {
                recipe.Ingredients.Add(recipeIngredient);
            }
            else
            {
                db.RecipeIngredients.Add(recipeIngredient);
            }
        }
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var recipe = await db.Recipes
            .Include(candidate => candidate.CoverPhoto)
            .Include(candidate => candidate.Steps)
                .ThenInclude(step => step.Photo)
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (recipe is null)
        {
            return RecipeNotFound(id);
        }

        if (recipe.CoverPhoto is not null)
        {
            db.RecipePhotos.Remove(recipe.CoverPhoto);
            recipe.CoverPhoto = null;
            recipe.CoverPhotoId = null;
        }

        foreach (var step in recipe.Steps)
        {
            if (step.Photo is not null)
            {
                db.RecipePhotos.Remove(step.Photo);
                step.Photo = null;
                step.PhotoId = null;
            }
        }

        db.RecipeSteps.RemoveRange(recipe.Steps);
        db.Recipes.Remove(recipe);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> GetCoverPhotoAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var photo = await db.Recipes
            .AsNoTracking()
            .Where(recipe => recipe.Id == id && recipe.CoverPhotoId != null)
            .Select(recipe => new PhotoRow(recipe.CoverPhoto!.Data, recipe.CoverPhoto.ContentType))
            .SingleOrDefaultAsync(cancellationToken);
        return photo is null
            ? PhotoNotFound($"Cover photo for recipe '{id}' was not found.")
            : TypedResults.File(photo.Data, photo.ContentType);
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> GetStepPhotoAsync(
        Guid id,
        Guid stepId,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var photo = await db.RecipeSteps
            .AsNoTracking()
            .Where(step => step.RecipeId == id && step.Id == stepId && step.PhotoId != null)
            .Select(step => new PhotoRow(step.Photo!.Data, step.Photo.ContentType))
            .SingleOrDefaultAsync(cancellationToken);
        return photo is null
            ? PhotoNotFound($"Photo for recipe '{id}' step '{stepId}' was not found.")
            : TypedResults.File(photo.Data, photo.ContentType);
    }

    private static async Task<(ProcessedMedia? Media, ProblemHttpResult? Error)> ProcessMediaAsync(
        ValidatedRecipe input,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        RecipePhoto? coverPhoto = null;
        if (input.CoverPhotoFile is not null)
        {
            var result = await RecipePhotoProcessor.ProcessAsync(
                "coverPhoto",
                input.CoverPhotoFile,
                Guid.NewGuid(),
                now,
                cancellationToken);
            if (!result.Succeeded)
            {
                return (null, result.ToProblem());
            }

            coverPhoto = result.Photo;
        }

        var stepPhotos = new Dictionary<int, RecipePhoto>();
        foreach (var (position, file) in input.StepPhotoFiles)
        {
            var result = await RecipePhotoProcessor.ProcessAsync(
                $"stepPhoto_{position}",
                file,
                Guid.NewGuid(),
                now,
                cancellationToken);
            if (!result.Succeeded)
            {
                return (null, result.ToProblem());
            }

            stepPhotos[position] = result.Photo!;
        }

        return (new ProcessedMedia(coverPhoto, stepPhotos), null);
    }

    private static async Task<RecipeReadResult> ReadMultipartRecipeAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return ValidationFailure("A multipart/form-data request with a recipe part is required.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return PayloadTooLargeFailure("The uploaded files exceed the request size limit.");
        }
        catch (InvalidDataException exception)
        {
            if (exception.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase))
            {
                return PayloadTooLargeFailure("The uploaded files exceed the request size limit.");
            }

            return ValidationFailure("The multipart request could not be read.");
        }

        var recipeJson = form["recipe"].ToString();
        if (string.IsNullOrWhiteSpace(recipeJson))
        {
            return ValidationFailure("A recipe JSON part is required.");
        }

        RecipeWriteRequest? recipeRequest;
        try
        {
            recipeRequest = JsonSerializer.Deserialize<RecipeWriteRequest>(recipeJson, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return ValidationFailure("The recipe part must be valid JSON.");
        }

        if (recipeRequest is null)
        {
            return ValidationFailure("The recipe part must be a JSON object.");
        }

        var files = new Dictionary<string, IFormFile>(StringComparer.Ordinal);
        foreach (var file in form.Files)
        {
            if (string.IsNullOrEmpty(file.Name))
            {
                return ValidationFailure("Every file part must be named.");
            }

            if (!files.TryAdd(file.Name, file))
            {
                return new RecipeReadResult(
                    null,
                    EmptyFiles,
                    TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [file.Name] = [$"Only one '{file.Name}' file part is allowed."],
                    }),
                    null);
            }
        }

        return new RecipeReadResult(recipeRequest, files, null, null);
    }

    private static async Task<RecipeReadResult> ReadJsonRecipeAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var recipeRequest = await JsonSerializer.DeserializeAsync<RecipeWriteRequest>(
                request.Body,
                JsonSerializerOptions.Web,
                cancellationToken);
            if (recipeRequest is null)
            {
                return ProblemFailure("The recipe request must be a JSON object.");
            }

            return new RecipeReadResult(recipeRequest, EmptyFiles, null, null);
        }
        catch (JsonException)
        {
            return ProblemFailure("The recipe request must be valid JSON.");
        }
    }

    private static RecipeReadResult ValidationFailure(string message) =>
        new(null, EmptyFiles, InvalidRecipePart(message), null);

    private static RecipeReadResult ProblemFailure(string message) =>
        new(
            null,
            EmptyFiles,
            null,
            TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Bad Request",
                detail: message));

    private static RecipeReadResult PayloadTooLargeFailure(string message) =>
        new(
            null,
            EmptyFiles,
            null,
            TypedResults.Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "Payload Too Large",
                detail: message));

    private static async Task<(ValidatedRecipe? Input, Dictionary<string, string[]> Errors)> ValidateRequestAsync(
        RecipeWriteRequest? request,
        Recipe? existing,
        IReadOnlyDictionary<string, IFormFile> files,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (request is null)
        {
            errors["recipe"] = ["A recipe is required."];
            return (null, errors);
        }

        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors["title"] = ["Title is required."];
        }
        else if (title.Length > MaxTitleLength)
        {
            errors["title"] = [$"Title must be {MaxTitleLength} characters or fewer."];
        }

        if (request.Rating is { } rating && (rating < 1 || rating > 5))
        {
            errors["rating"] = ["Rating must be a whole number from 1 through 5."];
        }

        if (request.PrepTimeMinutes is { } prepTimeMinutes && prepTimeMinutes <= 0)
        {
            errors["prepTimeMinutes"] = ["Prep time must be a positive whole number of minutes."];
        }

        if (request.CookTimeMinutes is { } cookTimeMinutes && cookTimeMinutes <= 0)
        {
            errors["cookTimeMinutes"] = ["Cook time must be a positive whole number of minutes."];
        }

        if (request.Servings is { } servings && servings <= 0)
        {
            errors["servings"] = ["Servings must be a positive whole number."];
        }

        var notes = request.Notes?.Trim();
        if (notes is { Length: 0 })
        {
            notes = null;
        }
        else if (notes is { Length: > MaxNotesLength })
        {
            errors["notes"] = [$"Notes must be {MaxNotesLength} characters or fewer."];
        }

        var coverPhotoId = request.CoverPhotoId;
        if (coverPhotoId is not null)
        {
            if (existing is null)
            {
                errors["coverPhotoId"] = ["Cover photo identifier must be omitted when creating a recipe."];
            }
            else if (existing.CoverPhotoId != coverPhotoId)
            {
                errors["coverPhotoId"] = ["Cover photo identifier is not valid for this recipe."];
            }
        }

        var tagIds = (request.TagIds ?? []).Distinct().ToList();
        if (tagIds.Count > 0)
        {
            var existingTagIds = await db.Tags
                .AsNoTracking()
                .Where(tag => tagIds.Contains(tag.Id))
                .Select(tag => tag.Id)
                .ToListAsync(cancellationToken);
            if (existingTagIds.Count != tagIds.Count)
            {
                errors["tagIds"] = ["One or more tags were not found."];
            }
        }

        var ingredientLines = request.Ingredients ?? [];

        var existingIngredientIds = existing is null
            ? []
            : existing.Ingredients.Select(line => line.IngredientId).ToHashSet();
        var requestedIngredientIds = ingredientLines
            .Where(line => line is not null && line.IngredientId is { } id && id != Guid.Empty)
            .Select(line => line!.IngredientId!.Value)
            .Distinct()
            .ToList();
        var ingredientsById = requestedIngredientIds.Count == 0
            ? []
            : await db.Ingredients
                .AsNoTracking()
                .Where(ingredient => requestedIngredientIds.Contains(ingredient.Id))
                .ToDictionaryAsync(ingredient => ingredient.Id, ingredient => ingredient.Archived, cancellationToken);

        var validatedIngredients = new List<ValidatedIngredientLine>();
        var nextIngredientPosition = 1;
        for (var index = 0; index < ingredientLines.Count; index++)
        {
            var prefix = $"ingredients[{index}]";
            var line = ingredientLines[index];
            if (line is null)
            {
                errors[prefix] = ["Recipe ingredient line is required."];
                nextIngredientPosition++;
                continue;
            }

            if (line.SectionBreak)
            {
                if (line.IngredientId is not null ||
                    !string.IsNullOrWhiteSpace(line.Quantity) ||
                    !string.IsNullOrWhiteSpace(line.Unit) ||
                    !string.IsNullOrWhiteSpace(line.Note))
                {
                    errors[prefix] = ["Section break lines cannot include ingredient fields."];
                }

                nextIngredientPosition++;
                continue;
            }

            var linePosition = nextIngredientPosition;
            nextIngredientPosition++;
            var lineValid = true;
            if (line.IngredientId is not { } ingredientId || ingredientId == Guid.Empty)
            {
                errors[$"{prefix}.ingredientId"] = ["Ingredient is required."];
                lineValid = false;
            }
            else if (!ingredientsById.TryGetValue(ingredientId, out var archived))
            {
                errors[$"{prefix}.ingredientId"] = ["Ingredient was not found."];
                lineValid = false;
            }
            else if (archived && !existingIngredientIds.Contains(ingredientId))
            {
                errors[$"{prefix}.ingredientId"] = ["Archived ingredients cannot be used in new recipe lines."];
                lineValid = false;
            }

            var quantityValid = QuantityUnits.TryParseQuantity(line.Quantity, out var parsedQuantity);
            if (!quantityValid)
            {
                errors[$"{prefix}.quantity"] = ["Quantity must be a positive decimal with at most six decimal places."];
                lineValid = false;
            }

            var unitValid = QuantityUnits.TryGetConversion(line.Unit, out var canonicalUnit, out var factor);
            if (!unitValid)
            {
                errors[$"{prefix}.unit"] = [$"Unit must be one of: {string.Join(", ", QuantityUnits.SupportedUnits)}."];
                lineValid = false;
            }

            var canonicalQuantity = 0m;
            if (quantityValid && unitValid)
            {
                canonicalQuantity = parsedQuantity * factor;
                if (canonicalQuantity > QuantityUnits.MaxCanonicalQuantity)
                {
                    errors[$"{prefix}.quantity"] = ["Quantity is too large."];
                    lineValid = false;
                }
            }

            var note = line.Note?.Trim();
            if (note is { Length: 0 })
            {
                note = null;
            }
            else if (note is { Length: > MaxIngredientNoteLength })
            {
                errors[$"{prefix}.note"] = [$"Note must be {MaxIngredientNoteLength} characters or fewer."];
                lineValid = false;
            }

            if (lineValid)
            {
                validatedIngredients.Add(new ValidatedIngredientLine(
                    line.IngredientId!.Value,
                    canonicalQuantity,
                    canonicalUnit,
                    note,
                    linePosition));
            }
        }

        if (validatedIngredients.Count == 0)
        {
            errors["ingredients"] = ["At least one ingredient line is required."];
        }

        var stepRequests = request.Steps ?? [];
        if (stepRequests.Count == 0)
        {
            errors["steps"] = ["At least one recipe step is required."];
        }

        var existingSteps = existing is null
            ? new Dictionary<Guid, RecipeStep>()
            : existing.Steps.ToDictionary(step => step.Id);
        var submittedStepIds = new HashSet<Guid>();
        var validatedSteps = new List<ValidatedStep>();
        for (var index = 0; index < stepRequests.Count; index++)
        {
            var prefix = $"steps[{index}]";
            var step = stepRequests[index];
            if (step is null)
            {
                errors[prefix] = ["Recipe step is required."];
                continue;
            }

            var stepValid = true;
            var instruction = step.Instruction?.Trim() ?? string.Empty;
            if (instruction.Length == 0)
            {
                errors[$"{prefix}.instruction"] = ["Instruction is required."];
                stepValid = false;
            }

            Guid? stepId = null;
            if (step.Id is { } requestedStepId)
            {
                if (existing is null)
                {
                    errors[$"{prefix}.id"] = ["Step identifier must be omitted when creating a recipe."];
                    stepValid = false;
                }
                else if (!existingSteps.ContainsKey(requestedStepId) || !submittedStepIds.Add(requestedStepId))
                {
                    errors[$"{prefix}.id"] = ["Step identifier is not valid for this recipe."];
                    stepValid = false;
                }
                else
                {
                    stepId = requestedStepId;
                }
            }

            Guid? photoId = null;
            if (step.PhotoId is { } requestedPhotoId)
            {
                if (existing is null)
                {
                    errors[$"{prefix}.photoId"] = ["Step photo identifier must be omitted when creating a recipe."];
                    stepValid = false;
                }
                else if (stepId is null || existingSteps[stepId.Value].PhotoId != requestedPhotoId)
                {
                    errors[$"{prefix}.photoId"] = ["Step photo identifier is not valid for this step."];
                    stepValid = false;
                }
                else
                {
                    photoId = requestedPhotoId;
                }
            }

            if (stepValid)
            {
                validatedSteps.Add(new ValidatedStep(stepId, instruction, photoId));
            }
        }

        var coverPhotoFile = files.TryGetValue("coverPhoto", out var coverFile) ? coverFile : null;
        var stepPhotoFiles = new Dictionary<int, IFormFile>();
        foreach (var (partName, file) in files)
        {
            if (partName == "coverPhoto")
            {
                continue;
            }

            if (!partName.StartsWith("stepPhoto_", StringComparison.Ordinal))
            {
                errors[partName] = ["Unknown photo part. Use coverPhoto or stepPhoto_{position}."];
                continue;
            }

            var suffix = partName["stepPhoto_".Length..];
            if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var position) || position < 0)
            {
                errors[partName] = ["Step photo parts must use stepPhoto_{position} with a zero-based step position."];
                continue;
            }

            if (position >= stepRequests.Count || stepRequests[position] is null)
            {
                errors["steps"] = [$"Photo was uploaded for step position {position}, but no such step was submitted."];
                continue;
            }

            stepPhotoFiles[position] = file;
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new ValidatedRecipe(
            title,
            request.Rating,
            request.PrepTimeMinutes,
            request.CookTimeMinutes,
            request.Servings,
            notes,
            coverPhotoId,
            coverPhotoFile,
            stepPhotoFiles,
            tagIds,
            validatedIngredients,
            validatedSteps), errors);
    }

    private static async Task<RecipeResponse?> LoadResponseAsync(
        AppDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        var row = await ProjectRows(db.Recipes.AsNoTracking().Where(recipe => recipe.Id == id))
            .SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : ToResponse(row);
    }

    private static IQueryable<RecipeRow> ProjectRows(IQueryable<Recipe> query) =>
        query.Select(recipe => new RecipeRow(
            recipe.Id,
            recipe.Title,
            recipe.Rating,
            recipe.PrepTimeMinutes,
            recipe.CookTimeMinutes,
            recipe.Servings,
            recipe.Notes,
            recipe.CreatedAt,
            recipe.UpdatedAt,
            recipe.CoverPhotoId,
            recipe.RecipeTags
                .OrderBy(recipeTag => recipeTag.Tag.Name)
                .Select(recipeTag => new RecipeTagRow(recipeTag.Tag.Id, recipeTag.Tag.Name))
                .ToList(),
            recipe.Ingredients
                .OrderBy(ingredient => ingredient.Position)
                .Select(ingredient => new RecipeIngredientRow(
                    ingredient.Id,
                    ingredient.Position,
                    ingredient.IngredientId,
                    ingredient.Ingredient.Name,
                    ingredient.Quantity,
                    ingredient.Unit,
                    ingredient.Note))
                .ToList(),
            recipe.Steps
                .OrderBy(step => step.Position)
                .Select(step => new RecipeStepRow(step.Id, step.Position, step.Instruction, step.PhotoId))
                .ToList()));

    private static RecipeResponse ToResponse(RecipeRow row) =>
        new(
            row.Id,
            row.Title,
            row.Rating,
            row.PrepTimeMinutes,
            row.CookTimeMinutes,
            row.Servings,
            row.Notes,
            row.Tags.Select(tag => new TagEndpoints.TagResponse(tag.Id, tag.Name)).ToList(),
            row.CoverPhotoId,
            row.CoverPhotoId is null ? null : $"/api/recipes/{row.Id}/cover",
            row.Ingredients
                .Select(ingredient => new RecipeIngredientResponse(
                    ingredient.Id,
                    ingredient.Position,
                    ingredient.IngredientId,
                    ingredient.IngredientName,
                    QuantityUnits.FormatQuantity(ingredient.Quantity),
                    ingredient.Unit,
                    ingredient.Note))
                .ToList(),
            row.Steps
                .Select(step => new RecipeStepResponse(
                    step.Id,
                    step.Position,
                    step.Instruction,
                    step.PhotoId,
                    step.PhotoId is null ? null : $"/api/recipes/{row.Id}/steps/{step.Id}/photo"))
                .ToList(),
            FormatTimestamp(row.CreatedAt),
            FormatTimestamp(row.UpdatedAt));

    private static string FormatTimestamp(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    private static ValidationProblem InvalidRecipePart(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["recipe"] = [message] });

    private static ProblemHttpResult RecipeNotFound(Guid id) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Recipe not found",
            detail: $"Recipe '{id}' was not found.");

    private static ProblemHttpResult PhotoNotFound(string detail) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Photo not found",
            detail: detail);

    private sealed record RecipeRow(
        Guid Id,
        string Title,
        int? Rating,
        int? PrepTimeMinutes,
        int? CookTimeMinutes,
        int? Servings,
        string? Notes,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        Guid? CoverPhotoId,
        List<RecipeTagRow> Tags,
        List<RecipeIngredientRow> Ingredients,
        List<RecipeStepRow> Steps);

    private sealed record RecipeTagRow(Guid Id, string Name);

    private sealed record RecipeIngredientRow(
        Guid Id,
        int Position,
        Guid IngredientId,
        string IngredientName,
        decimal Quantity,
        string Unit,
        string? Note);

    private sealed record RecipeStepRow(Guid Id, int Position, string Instruction, Guid? PhotoId);

    private sealed record PhotoRow(byte[] Data, string ContentType);

    private sealed record ProcessedMedia(
        RecipePhoto? CoverPhoto,
        IReadOnlyDictionary<int, RecipePhoto> StepPhotos);

    private sealed record ValidatedRecipe(
        string Title,
        int? Rating,
        int? PrepTimeMinutes,
        int? CookTimeMinutes,
        int? Servings,
        string? Notes,
        Guid? CoverPhotoId,
        IFormFile? CoverPhotoFile,
        IReadOnlyDictionary<int, IFormFile> StepPhotoFiles,
        IReadOnlyList<Guid> TagIds,
        IReadOnlyList<ValidatedIngredientLine> Ingredients,
        IReadOnlyList<ValidatedStep> Steps);

    private sealed record ValidatedIngredientLine(
        Guid IngredientId,
        decimal Quantity,
        string Unit,
        string? Note,
        int Position);

    private sealed record ValidatedStep(Guid? Id, string Instruction, Guid? PhotoId);

    private sealed record RecipeReadResult(
        RecipeWriteRequest? Request,
        IReadOnlyDictionary<string, IFormFile> Files,
        ValidationProblem? ValidationError,
        ProblemHttpResult? ProblemError);

    public sealed class RecipeWriteRequest
    {
        public string? Title { get; set; }

        public int? Rating { get; set; }

        public int? PrepTimeMinutes { get; set; }

        public int? CookTimeMinutes { get; set; }

        public int? Servings { get; set; }

        public string? Notes { get; set; }

        public Guid? CoverPhotoId { get; set; }

        public List<Guid>? TagIds { get; set; }

        public List<RecipeIngredientRequest?>? Ingredients { get; set; }

        public List<RecipeStepRequest?>? Steps { get; set; }
    }

    public sealed class RecipeIngredientRequest
    {
        public bool SectionBreak { get; set; }

        public Guid? IngredientId { get; set; }

        public string? Quantity { get; set; }

        public string? Unit { get; set; }

        public string? Note { get; set; }
    }

    public sealed class RecipeStepRequest
    {
        public Guid? Id { get; set; }

        public string? Instruction { get; set; }

        public Guid? PhotoId { get; set; }
    }

    public sealed record RecipeResponse(
        Guid Id,
        string Title,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Rating,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PrepTimeMinutes,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CookTimeMinutes,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Servings,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Notes,
        IReadOnlyList<TagEndpoints.TagResponse> Tags,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? CoverPhotoId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CoverPhotoUrl,
        IReadOnlyList<RecipeIngredientResponse> Ingredients,
        IReadOnlyList<RecipeStepResponse> Steps,
        string CreatedAt,
        string UpdatedAt);

    public sealed record RecipeIngredientResponse(
        Guid Id,
        int Position,
        Guid IngredientId,
        string IngredientName,
        string Quantity,
        string Unit,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note);

    public sealed record RecipeStepResponse(
        Guid Id,
        int Position,
        string Instruction,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? PhotoId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PhotoUrl);
}
