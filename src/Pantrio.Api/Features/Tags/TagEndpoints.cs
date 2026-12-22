using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;

namespace Pantrio.Api.Features.Tags;

public static class TagEndpoints
{
    private const int MaxNameLength = 100;

    public static IEndpointRouteBuilder MapTagEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var tags = endpoints.MapGroup("/tags");

        tags.MapGet("/", ListAsync)
            .WithSummary("List Tags")
            .WithDescription("Returns all Tags.");

        tags.MapGet("/{id:guid}", GetAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Retrieve a Tag")
            .WithDescription("Returns the requested Tag, or 404 when it does not exist.");

        tags.MapPost("/", CreateAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Create a Tag")
            .WithDescription("Creates a Tag with a trimmed, case-insensitively unique name.");

        tags.MapPatch("/{id:guid}", RenameAsync)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Rename a Tag")
            .WithDescription("Renames a Tag. The new name is trimmed and compared case-insensitively.");

        tags.MapDelete("/{id:guid}", DeleteAsync)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Delete a Tag")
            .WithDescription("Deletes a Tag and removes its Recipe associations without deleting Recipes.");

        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<TagResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var tags = await db.Tags
            .AsNoTracking()
            .Select(tag => new TagResponse(tag.Id, tag.Name))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<TagResponse>>(tags);
    }

    private static async Task<Results<Ok<TagResponse>, ProblemHttpResult>> GetAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var tag = await db.Tags
            .AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new TagResponse(candidate.Id, candidate.Name))
            .SingleOrDefaultAsync(cancellationToken);

        return tag is null ? TagNotFound(id) : TypedResults.Ok(tag);
    }

    private static async Task<Results<Created<TagResponse>, ProblemHttpResult>> CreateAsync(
        [Required] TagRequest? request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var name = request!.Name;
        var normalizedName = NormalizeName(name);
        var existing = await FindConflictAsync(db, normalizedName, null, cancellationToken);
        if (existing is not null)
        {
            return TagConflict(existing);
        }

        var tag = new Tag
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalizedName,
        };
        db.Tags.Add(tag);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            existing = await FindConflictAsync(db, normalizedName, null, cancellationToken);
            if (existing is not null)
            {
                return TagConflict(existing);
            }

            throw;
        }

        var response = new TagResponse(tag.Id, tag.Name);
        return TypedResults.Created($"/api/tags/{tag.Id}", response);
    }

    private static async Task<Results<Ok<TagResponse>, ProblemHttpResult>> RenameAsync(
        Guid id,
        [Required] TagRequest? request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var tag = await db.Tags.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (tag is null)
        {
            return TagNotFound(id);
        }

        var name = request!.Name;
        var normalizedName = NormalizeName(name);
        var existing = await FindConflictAsync(db, normalizedName, id, cancellationToken);
        if (existing is not null)
        {
            return TagConflict(existing);
        }

        tag.Name = name;
        tag.NormalizedName = normalizedName;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            existing = await FindConflictAsync(db, normalizedName, id, cancellationToken);
            if (existing is not null)
            {
                return TagConflict(existing);
            }

            throw;
        }

        return TypedResults.Ok(new TagResponse(tag.Id, tag.Name));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var tag = await db.Tags.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (tag is null)
        {
            return TagNotFound(id);
        }

        db.Tags.Remove(tag);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static string NormalizeName(string name) => name.ToUpperInvariant();

    private static async Task<Tag?> FindConflictAsync(
        AppDbContext db,
        string normalizedName,
        Guid? excludingId,
        CancellationToken cancellationToken)
    {
        var query = db.Tags.AsNoTracking().Where(candidate => candidate.NormalizedName == normalizedName);
        if (excludingId is { } id)
        {
            query = query.Where(candidate => candidate.Id != id);
        }

        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    private static ProblemHttpResult TagNotFound(Guid id) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Tag not found",
            detail: $"Tag '{id}' was not found.");

    private static ProblemHttpResult TagConflict(Tag existing) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Tag already exists",
            detail: $"A tag named \"{existing.Name}\" already exists.",
            extensions: new Dictionary<string, object?> { ["existingId"] = existing.Id });

    public sealed class TagRequest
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

    public sealed record TagResponse(Guid Id, string Name);
}
