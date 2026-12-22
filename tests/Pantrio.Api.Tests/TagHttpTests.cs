using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Recipes;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class TagHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Tag_lifecycle_creates_trims_lists_renames_and_deletes()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var create = await client.PostAsJsonAsync("/api/tags", new { name = "  Dinner  " });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("application/json", create.Content.Headers.ContentType?.MediaType);
        var created = await create.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Dinner", created.Name);
        Assert.Equal($"/api/tags/{created.Id}", create.Headers.Location?.OriginalString);

        var get = await client.GetAsync($"/api/tags/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(created, await get.Content.ReadFromJsonAsync<TagDto>());

        var list = await client.GetFromJsonAsync<TagDto[]>("/api/tags");
        Assert.NotNull(list);
        Assert.Equal(new[] { created }, list);

        using var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{created.Id}")
        {
            Content = JsonContent.Create(new { name = "  Supper  " }),
        };
        var rename = await client.SendAsync(patch);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        var renamed = await rename.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(renamed);
        Assert.Equal(created.Id, renamed.Id);
        Assert.Equal("Supper", renamed.Name);

        Assert.Equal(renamed, await client.GetFromJsonAsync<TagDto>($"/api/tags/{created.Id}"));
        Assert.Equal(new[] { renamed }, await client.GetFromJsonAsync<TagDto[]>("/api/tags"));

        var delete = await client.DeleteAsync($"/api/tags/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tags/{created.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<TagDto[]>("/api/tags"))!);
    }

    [Fact]
    public async Task Tag_requests_validate_input_and_return_problem_details_for_missing_tags()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymous = await client.GetAsync("/api/tags");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var missingId = Guid.NewGuid();
        var missing = await client.GetAsync($"/api/tags/{missingId}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Contains(missingId.ToString(), problem.RootElement.GetProperty("detail").GetString());
        }

        var missingDelete = await client.DeleteAsync($"/api/tags/{missingId}");
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
        Assert.Equal("application/problem+json", missingDelete.Content.Headers.ContentType?.MediaType);

        using (var patchMissing = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{missingId}")
               {
                   Content = JsonContent.Create(new { name = "Dinner" }),
               })
        {
            var missingPatch = await client.SendAsync(patchMissing);
            Assert.Equal(HttpStatusCode.NotFound, missingPatch.StatusCode);
            Assert.Equal("application/problem+json", missingPatch.Content.Headers.ContentType?.MediaType);
        }

        foreach (var invalid in new[]
                 {
                     new { name = (string?)null },
                     new { name = (string?)"   " },
                     new { name = (string?)new string('x', 101) },
                 })
        {
            var invalidCreate = await client.PostAsJsonAsync("/api/tags", invalid);
            Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
            Assert.Equal("application/problem+json", invalidCreate.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await invalidCreate.Content.ReadAsStringAsync());
            Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
            Assert.NotEmpty(problem.RootElement.GetProperty("errors").GetProperty("name").EnumerateArray().ToArray());
        }

        var malformed = await client.PostAsync(
            "/api/tags",
            new StringContent("{not json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("application/problem+json", malformed.Content.Headers.ContentType?.MediaType);

        foreach (var emptyBody in new[] { string.Empty, "{}" })
        {
            var missingName = await client.PostAsync(
                "/api/tags",
                new StringContent(emptyBody, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
            Assert.Equal("application/problem+json", missingName.Content.Headers.ContentType?.MediaType);
        }

        Assert.Empty((await client.GetFromJsonAsync<TagDto[]>("/api/tags"))!);

        var create = await client.PostAsJsonAsync("/api/tags", new { name = "Dinner" });
        var created = await create.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(created);

        using var blankPatch = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{created.Id}")
        {
            Content = JsonContent.Create(new { name = "  " }),
        };
        var invalidPatch = await client.SendAsync(blankPatch);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatch.StatusCode);
        Assert.Equal("application/problem+json", invalidPatch.Content.Headers.ContentType?.MediaType);
        Assert.Equal(created, await client.GetFromJsonAsync<TagDto>($"/api/tags/{created.Id}"));
    }

    [Fact]
    public async Task Tag_names_are_trimmed_and_unique_case_insensitively()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var createDinner = await client.PostAsJsonAsync("/api/tags", new { name = "Dinner" });
        Assert.Equal(HttpStatusCode.Created, createDinner.StatusCode);
        var dinner = await createDinner.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(dinner);

        foreach (var duplicate in new[] { "dinner", "  DINNER  ", "DiNnEr" })
        {
            var conflict = await client.PostAsJsonAsync("/api/tags", new { name = duplicate });
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await conflict.Content.ReadAsStringAsync());
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(dinner.Id.ToString(), problem.RootElement.GetProperty("existingId").GetString());
            Assert.Contains("Dinner", problem.RootElement.GetProperty("detail").GetString());
        }

        Assert.Equal(new[] { dinner }, await client.GetFromJsonAsync<TagDto[]>("/api/tags"));

        var createLunch = await client.PostAsJsonAsync("/api/tags", new { name = "Lunch" });
        Assert.Equal(HttpStatusCode.Created, createLunch.StatusCode);
        var lunch = await createLunch.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(lunch);

        using var renameConflictRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{lunch.Id}")
        {
            Content = JsonContent.Create(new { name = "dinner" }),
        };
        var renameConflict = await client.SendAsync(renameConflictRequest);
        Assert.Equal(HttpStatusCode.Conflict, renameConflict.StatusCode);
        Assert.Equal("application/problem+json", renameConflict.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await renameConflict.Content.ReadAsStringAsync()))
        {
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(dinner.Id.ToString(), problem.RootElement.GetProperty("existingId").GetString());
        }

        Assert.Equal(lunch, await client.GetFromJsonAsync<TagDto>($"/api/tags/{lunch.Id}"));
        var listedTags = await client.GetFromJsonAsync<TagDto[]>("/api/tags");
        Assert.NotNull(listedTags);
        Assert.Equal(2, listedTags.Length);
        Assert.Contains(dinner, listedTags);
        Assert.Contains(lunch, listedTags);

        using var selfRenameRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{dinner.Id}")
        {
            Content = JsonContent.Create(new { name = "  DINNER  " }),
        };
        var selfRename = await client.SendAsync(selfRenameRequest);
        Assert.Equal(HttpStatusCode.OK, selfRename.StatusCode);
        var renamedDinner = await selfRename.Content.ReadFromJsonAsync<TagDto>();
        Assert.Equal(dinner.Id, renamedDinner!.Id);
        Assert.Equal("DINNER", renamedDinner.Name);

        var lunchStillOriginal = await client.GetFromJsonAsync<TagDto>($"/api/tags/{lunch.Id}");
        Assert.Equal("Lunch", lunchStillOriginal!.Name);
    }

    [Fact]
    public async Task Renaming_and_deleting_a_tag_updates_recipe_associations_without_deleting_recipes()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var createDinner = await client.PostAsJsonAsync("/api/tags", new { name = "Dinner" });
        Assert.Equal(HttpStatusCode.Created, createDinner.StatusCode);
        var dinner = await createDinner.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(dinner);

        var recipeId = Guid.NewGuid();
        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Recipes.Add(new Recipe { Id = recipeId, Title = "Tomato soup" });
            db.RecipeTags.Add(new RecipeTag { RecipeId = recipeId, TagId = dinner.Id });
            await db.SaveChangesAsync();
        }

        using var renameRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/tags/{dinner.Id}")
        {
            Content = JsonContent.Create(new { name = "Supper" }),
        };
        var rename = await client.SendAsync(renameRequest);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);

        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var recipeTagName = await db.RecipeTags
                .Where(recipeTag => recipeTag.RecipeId == recipeId)
                .Select(recipeTag => recipeTag.Tag.Name)
                .SingleAsync();
            Assert.Equal("Supper", recipeTagName);
        }

        var delete = await client.DeleteAsync($"/api/tags/{dinner.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await db.Recipes.AnyAsync(recipe => recipe.Id == recipeId));
            Assert.False(await db.RecipeTags.AnyAsync(recipeTag => recipeTag.RecipeId == recipeId));
        }
    }

    private sealed record TagDto(Guid Id, string Name);
}
