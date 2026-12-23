using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class IngredientHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Ingredient_create_get_and_list_return_the_catalog_resource()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymous = await client.GetAsync("/api/ingredients");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var create = await client.PostAsJsonAsync("/api/ingredients", new { name = "  Tomato  " });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("application/json", create.Content.Headers.ContentType?.MediaType);
        var created = await create.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Tomato", created.Name);
        Assert.False(created.Archived);
        Assert.Equal($"/api/ingredients/{created.Id}", create.Headers.Location?.OriginalString);

        var get = await client.GetAsync($"/api/ingredients/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        AssertMatches(created, await get.Content.ReadFromJsonAsync<IngredientDto>());

        var list = await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients");
        Assert.NotNull(list);
        var listed = Assert.Single(list);
        AssertMatches(created, listed);
    }

    [Fact]
    public async Task Ingredient_names_are_trimmed_and_unique_case_insensitively()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var createTomato = await client.PostAsJsonAsync("/api/ingredients", new { name = "Tomato" });
        Assert.Equal(HttpStatusCode.Created, createTomato.StatusCode);
        var tomato = await createTomato.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(tomato);

        foreach (var duplicate in new[] { new { name = "tomato" }, new { name = "  TOMATO  " } })
        {
            var conflict = await client.PostAsJsonAsync("/api/ingredients", duplicate);
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await conflict.Content.ReadAsStringAsync());
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(tomato.Id.ToString(), problem.RootElement.GetProperty("existingId").GetString());
            Assert.Contains("Tomato", problem.RootElement.GetProperty("detail").GetString());
        }

        foreach (var separateName in new[] { "Canned tomato", "Tomatoes" })
        {
            var separate = await client.PostAsJsonAsync("/api/ingredients", new { name = separateName });
            Assert.Equal(HttpStatusCode.Created, separate.StatusCode);
        }

        var listed = await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients");
        Assert.NotNull(listed);
        Assert.Equal(3, listed.Length);
        Assert.Contains(listed, ingredient => ingredient.Name == "Tomato");
        Assert.Contains(listed, ingredient => ingredient.Name == "Canned tomato");
        Assert.Contains(listed, ingredient => ingredient.Name == "Tomatoes");
    }

    [Fact]
    public async Task Ingredient_requests_validate_input_and_return_problem_details_for_missing_ingredients()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var missingId = Guid.NewGuid();
        var missing = await client.GetAsync($"/api/ingredients/{missingId}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Contains(missingId.ToString(), problem.RootElement.GetProperty("detail").GetString());
        }

        foreach (var invalid in new[]
                 {
                     new { name = (string?)null },
                     new { name = (string?)"   " },
                     new { name = (string?)new string('x', 101) },
                 })
        {
            var invalidCreate = await client.PostAsJsonAsync("/api/ingredients", invalid);
            Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
            Assert.Equal("application/problem+json", invalidCreate.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await invalidCreate.Content.ReadAsStringAsync());
            Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
            Assert.NotEmpty(problem.RootElement.GetProperty("errors").GetProperty("name").EnumerateArray().ToArray());
        }

        var malformed = await client.PostAsync(
            "/api/ingredients",
            new StringContent("{not json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("application/problem+json", malformed.Content.Headers.ContentType?.MediaType);

        foreach (var emptyBody in new[] { string.Empty, "{}" })
        {
            var missingName = await client.PostAsync(
                "/api/ingredients",
                new StringContent(emptyBody, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
            Assert.Equal("application/problem+json", missingName.Content.Headers.ContentType?.MediaType);
        }

        Assert.Empty((await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients"))!);

        var trimmed = await client.PostAsJsonAsync("/api/ingredients", new { name = "  Basil  " });
        Assert.Equal(HttpStatusCode.Created, trimmed.StatusCode);
        var basil = await trimmed.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(basil);
        Assert.Equal("Basil", basil.Name);
    }

    [Fact]
    public async Task Ingredient_patch_renames_an_ingredient()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var (tomatoId, _) = await CreateIngredientAsync(client, "Tomato");

        var rename = await PatchAsync(client, tomatoId, new { name = "  Cherry tomato  " });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Cherry tomato", false),
            await rename.Content.ReadFromJsonAsync<IngredientDto>());

        var selfCaseChange = await PatchAsync(client, tomatoId, new { name = "  CHERRY tomato  " });
        Assert.Equal(HttpStatusCode.OK, selfCaseChange.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "CHERRY tomato", false),
            await selfCaseChange.Content.ReadFromJsonAsync<IngredientDto>());

        var unchanged = await PatchAsync(client, tomatoId, new { name = "CHERRY tomato" });
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "CHERRY tomato", false),
            await unchanged.Content.ReadFromJsonAsync<IngredientDto>());

        AssertMatches(
            new IngredientDto(tomatoId, "CHERRY tomato", false),
            await client.GetFromJsonAsync<IngredientDto>($"/api/ingredients/{tomatoId}"));
        var listed = await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients");
        AssertMatches(new IngredientDto(tomatoId, "CHERRY tomato", false), Assert.Single(listed!));
    }

    [Fact]
    public async Task Ingredient_patch_validates_input_and_reports_missing_and_conflicting_ingredients()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var missingId = Guid.NewGuid();
        var missing = await PatchAsync(client, missingId, new { name = "Tomato" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Contains(missingId.ToString(), problem.RootElement.GetProperty("detail").GetString());
        }

        var (tomatoId, tomato) = await CreateIngredientAsync(client, "Tomato");
        var (basilId, basil) = await CreateIngredientAsync(client, "Basil");

        foreach (var invalid in new[]
                 {
                     new { name = (string?)null },
                     new { name = (string?)"   " },
                     new { name = (string?)new string('x', 101) },
                 })
        {
            var invalidPatch = await PatchAsync(client, basilId, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, invalidPatch.StatusCode);
            Assert.Equal("application/problem+json", invalidPatch.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await invalidPatch.Content.ReadAsStringAsync());
            Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
            Assert.NotEmpty(problem.RootElement.GetProperty("errors").GetProperty("name").EnumerateArray().ToArray());
        }

        var emptyBody = await PatchAsync(client, basilId, new { });
        Assert.Equal(HttpStatusCode.BadRequest, emptyBody.StatusCode);
        Assert.Equal("application/problem+json", emptyBody.Content.Headers.ContentType?.MediaType);

        var malformed = await client.SendAsync(new HttpRequestMessage(HttpMethod.Patch, $"/api/ingredients/{basilId}")
        {
            Content = new StringContent("{not json", Encoding.UTF8, "application/json"),
        });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("application/problem+json", malformed.Content.Headers.ContentType?.MediaType);

        var conflict = await PatchAsync(client, basilId, new { name = "TOMATO" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await conflict.Content.ReadAsStringAsync()))
        {
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(tomatoId.ToString(), problem.RootElement.GetProperty("existingId").GetString());
            Assert.Contains("Tomato", problem.RootElement.GetProperty("detail").GetString());
        }

        var reverseConflict = await PatchAsync(client, tomatoId, new { name = "  basil  " });
        Assert.Equal(HttpStatusCode.Conflict, reverseConflict.StatusCode);
        using (var problem = JsonDocument.Parse(await reverseConflict.Content.ReadAsStringAsync()))
        {
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(basilId.ToString(), problem.RootElement.GetProperty("existingId").GetString());
        }

        AssertMatches(tomato, await client.GetFromJsonAsync<IngredientDto>($"/api/ingredients/{tomatoId}"));
        AssertMatches(basil, await client.GetFromJsonAsync<IngredientDto>($"/api/ingredients/{basilId}"));
    }

    [Fact]
    public async Task Ingredient_archive_and_restore_toggle_availability_while_retaining_the_catalog_entry()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymousArchive = await client.PostAsync($"/api/ingredients/{Guid.NewGuid()}/archive", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousArchive.StatusCode);
        Assert.Equal("application/problem+json", anonymousArchive.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var (tomatoId, _) = await CreateIngredientAsync(client, "Tomato");

        var archive = await client.PostAsync($"/api/ingredients/{tomatoId}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Tomato", true),
            await archive.Content.ReadFromJsonAsync<IngredientDto>());

        var archivedAgain = await client.PostAsync($"/api/ingredients/{tomatoId}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archivedAgain.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Tomato", true),
            await archivedAgain.Content.ReadFromJsonAsync<IngredientDto>());

        AssertMatches(
            new IngredientDto(tomatoId, "Tomato", true),
            await client.GetFromJsonAsync<IngredientDto>($"/api/ingredients/{tomatoId}"));
        var listedWhileArchived = await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients");
        AssertMatches(new IngredientDto(tomatoId, "Tomato", true), Assert.Single(listedWhileArchived!));

        var archivedNameConflict = await client.PostAsJsonAsync("/api/ingredients", new { name = "tomato" });
        Assert.Equal(HttpStatusCode.Conflict, archivedNameConflict.StatusCode);
        using (var problem = JsonDocument.Parse(await archivedNameConflict.Content.ReadAsStringAsync()))
        {
            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(tomatoId.ToString(), problem.RootElement.GetProperty("existingId").GetString());
        }

        var renameArchived = await PatchAsync(client, tomatoId, new { name = "Plum tomato" });
        Assert.Equal(HttpStatusCode.OK, renameArchived.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Plum tomato", true),
            await renameArchived.Content.ReadFromJsonAsync<IngredientDto>());

        var restore = await client.PostAsync($"/api/ingredients/{tomatoId}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Plum tomato", false),
            await restore.Content.ReadFromJsonAsync<IngredientDto>());

        var restoreAgain = await client.PostAsync($"/api/ingredients/{tomatoId}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreAgain.StatusCode);
        AssertMatches(
            new IngredientDto(tomatoId, "Plum tomato", false),
            await restoreAgain.Content.ReadFromJsonAsync<IngredientDto>());

        var listedAfterRestore = await client.GetFromJsonAsync<IngredientDto[]>("/api/ingredients");
        AssertMatches(new IngredientDto(tomatoId, "Plum tomato", false), Assert.Single(listedAfterRestore!));

        var missingId = Guid.NewGuid();
        foreach (var action in new[] { "archive", "restore" })
        {
            var missing = await client.PostAsync($"/api/ingredients/{missingId}/{action}", null);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Contains(missingId.ToString(), problem.RootElement.GetProperty("detail").GetString());
        }
    }

    private static async Task<(Guid Id, IngredientDto Ingredient)> CreateIngredientAsync(HttpClient client, string name)
    {
        var create = await client.PostAsJsonAsync("/api/ingredients", new { name });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ingredient = await create.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(ingredient);
        return (ingredient.Id, ingredient);
    }

    private static Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid id, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/ingredients/{id}")
        {
            Content = JsonContent.Create(body),
        };
        return client.SendAsync(request);
    }

    private static void AssertMatches(IngredientDto expected, IngredientDto? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Archived, actual.Archived);
    }

    private sealed record IngredientDto(Guid Id, string Name, bool Archived);
}
