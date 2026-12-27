using System.Net;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class OpenApiTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task OpenApi_document_describes_typed_auth_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var login = paths.GetProperty("/api/auth/login").GetProperty("post");
        var loginResponses = login.GetProperty("responses");
        Assert.True(loginResponses.TryGetProperty("204", out var loginNoContent));
        Assert.False(loginNoContent.TryGetProperty("content", out _));
        Assert.True(loginResponses.TryGetProperty("400", out var loginBadRequest));
        Assert.True(loginBadRequest.GetProperty("content").TryGetProperty("application/problem+json", out _));
        Assert.True(loginResponses.TryGetProperty("401", out _));
        Assert.True(loginResponses.TryGetProperty("429", out _));
        Assert.True(login.TryGetProperty("requestBody", out _));

        var session = paths.GetProperty("/api/auth/session").GetProperty("get");
        var sessionResponses = session.GetProperty("responses");
        Assert.True(sessionResponses.TryGetProperty("204", out _));
        Assert.True(sessionResponses.TryGetProperty("401", out _));

        var logout = paths.GetProperty("/api/auth/logout").GetProperty("post");
        Assert.True(logout.GetProperty("responses").TryGetProperty("204", out _));
    }

    [Fact]
    public async Task OpenApi_document_describes_typed_tag_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var list = paths.GetProperty("/api/tags").GetProperty("get");
        Assert.True(list.GetProperty("responses").TryGetProperty("200", out var listOk));
        Assert.True(listOk.GetProperty("content").TryGetProperty("application/json", out _));

        var get = paths.GetProperty("/api/tags/{id}").GetProperty("get");
        var getResponses = get.GetProperty("responses");
        Assert.True(getResponses.TryGetProperty("200", out _));
        Assert.True(getResponses.TryGetProperty("404", out _));

        var create = paths.GetProperty("/api/tags").GetProperty("post");
        var createResponses = create.GetProperty("responses");
        Assert.True(createResponses.TryGetProperty("201", out _));
        Assert.True(createResponses.TryGetProperty("400", out _));
        Assert.True(createResponses.TryGetProperty("409", out _));

        var rename = paths.GetProperty("/api/tags/{id}").GetProperty("patch");
        var renameResponses = rename.GetProperty("responses");
        Assert.True(renameResponses.TryGetProperty("200", out _));
        Assert.True(renameResponses.TryGetProperty("400", out _));
        Assert.True(renameResponses.TryGetProperty("404", out _));
        Assert.True(renameResponses.TryGetProperty("409", out _));

        var delete = paths.GetProperty("/api/tags/{id}").GetProperty("delete");
        var deleteResponses = delete.GetProperty("responses");
        Assert.True(deleteResponses.TryGetProperty("204", out _));
        Assert.True(deleteResponses.TryGetProperty("404", out _));
    }

    [Fact]
    public async Task OpenApi_document_describes_typed_ingredient_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var list = paths.GetProperty("/api/ingredients").GetProperty("get");
        Assert.True(list.GetProperty("responses").TryGetProperty("200", out var listOk));
        Assert.True(listOk.GetProperty("content").TryGetProperty("application/json", out _));

        var get = paths.GetProperty("/api/ingredients/{id}").GetProperty("get");
        var getResponses = get.GetProperty("responses");
        Assert.True(getResponses.TryGetProperty("200", out _));
        Assert.True(getResponses.TryGetProperty("404", out _));

        var create = paths.GetProperty("/api/ingredients").GetProperty("post");
        var createResponses = create.GetProperty("responses");
        Assert.True(createResponses.TryGetProperty("201", out _));
        Assert.True(createResponses.TryGetProperty("400", out _));
        Assert.True(createResponses.TryGetProperty("409", out _));

        var update = paths.GetProperty("/api/ingredients/{id}").GetProperty("patch");
        var updateResponses = update.GetProperty("responses");
        Assert.True(updateResponses.TryGetProperty("200", out _));
        Assert.True(updateResponses.TryGetProperty("400", out _));
        Assert.True(updateResponses.TryGetProperty("404", out _));
        Assert.True(updateResponses.TryGetProperty("409", out _));

        foreach (var action in new[] { "archive", "restore" })
        {
            var result = paths.GetProperty($"/api/ingredients/{{id}}/{action}").GetProperty("post");
            var responses = result.GetProperty("responses");
            Assert.True(responses.TryGetProperty("200", out _));
            Assert.True(responses.TryGetProperty("404", out _));
        }
    }

    [Fact]
    public async Task OpenApi_document_describes_typed_inventory_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var list = paths.GetProperty("/api/inventory").GetProperty("get");
        Assert.True(list.GetProperty("responses").TryGetProperty("200", out var listOk));
        Assert.True(listOk.GetProperty("content").TryGetProperty("application/json", out _));

        var create = paths.GetProperty("/api/inventory").GetProperty("post");
        var createResponses = create.GetProperty("responses");
        Assert.True(createResponses.TryGetProperty("201", out _));
        Assert.True(createResponses.TryGetProperty("200", out _));
        Assert.True(createResponses.TryGetProperty("400", out _));

        var get = paths.GetProperty("/api/inventory/{id}").GetProperty("get");
        var getResponses = get.GetProperty("responses");
        Assert.True(getResponses.TryGetProperty("200", out _));
        Assert.True(getResponses.TryGetProperty("404", out _));

        var update = paths.GetProperty("/api/inventory/{id}").GetProperty("put");
        var updateResponses = update.GetProperty("responses");
        Assert.True(updateResponses.TryGetProperty("200", out _));
        Assert.True(updateResponses.TryGetProperty("400", out _));
        Assert.True(updateResponses.TryGetProperty("404", out _));

        var delete = paths.GetProperty("/api/inventory/{id}").GetProperty("delete");
        var deleteResponses = delete.GetProperty("responses");
        Assert.True(deleteResponses.TryGetProperty("204", out _));
        Assert.True(deleteResponses.TryGetProperty("404", out _));
    }

    [Fact]
    public async Task OpenApi_document_describes_typed_recipe_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var list = paths.GetProperty("/api/recipes").GetProperty("get");
        Assert.True(list.GetProperty("responses").TryGetProperty("200", out var listOk));
        Assert.True(listOk.GetProperty("content").TryGetProperty("application/json", out _));

        var create = paths.GetProperty("/api/recipes").GetProperty("post");
        var createResponses = create.GetProperty("responses");
        Assert.True(createResponses.TryGetProperty("201", out _));
        Assert.True(createResponses.TryGetProperty("400", out _));
        Assert.True(createResponses.TryGetProperty("413", out _));
        Assert.True(createResponses.TryGetProperty("415", out _));

        var get = paths.GetProperty("/api/recipes/{id}").GetProperty("get");
        var getResponses = get.GetProperty("responses");
        Assert.True(getResponses.TryGetProperty("200", out _));
        Assert.True(getResponses.TryGetProperty("404", out _));

        var update = paths.GetProperty("/api/recipes/{id}").GetProperty("put");
        var updateResponses = update.GetProperty("responses");
        Assert.True(updateResponses.TryGetProperty("200", out _));
        Assert.True(updateResponses.TryGetProperty("400", out _));
        Assert.True(updateResponses.TryGetProperty("404", out _));
        Assert.True(updateResponses.TryGetProperty("413", out _));
        Assert.True(updateResponses.TryGetProperty("415", out _));

        var delete = paths.GetProperty("/api/recipes/{id}").GetProperty("delete");
        var deleteResponses = delete.GetProperty("responses");
        Assert.True(deleteResponses.TryGetProperty("204", out _));
        Assert.True(deleteResponses.TryGetProperty("404", out _));

        foreach (var photoPath in new[]
                 {
                     "/api/recipes/{id}/cover",
                     "/api/recipes/{id}/steps/{stepId}/photo",
                 })
        {
            var photo = paths.GetProperty(photoPath).GetProperty("get");
            var photoResponses = photo.GetProperty("responses");
            Assert.True(photoResponses.TryGetProperty("200", out var photoOk));
            Assert.True(photoOk.GetProperty("content").TryGetProperty("image/webp", out _));
            Assert.True(photoResponses.TryGetProperty("404", out _));
        }
    }

    [Fact]
    public async Task OpenApi_document_describes_typed_cookable_responses()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");

        var cookable = paths.GetProperty("/api/recipes/cookable").GetProperty("get");
        var cookableResponses = cookable.GetProperty("responses");
        Assert.True(cookableResponses.TryGetProperty("200", out var cookableOk));
        Assert.True(cookableOk.GetProperty("content").TryGetProperty("application/json", out _));
    }

    [Fact]
    public async Task Scalar_api_reference_is_served_in_development()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
