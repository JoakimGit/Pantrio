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
    public async Task Scalar_api_reference_is_served_in_development()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
