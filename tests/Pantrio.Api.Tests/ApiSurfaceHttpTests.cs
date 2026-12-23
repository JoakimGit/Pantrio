using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class ApiSurfaceHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Protected_api_routes_require_session_and_return_problem_details()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymous = await client.GetAsync("/api/ingredients");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await anonymous.Content.ReadAsStringAsync()))
        {
            Assert.Equal(401, problem.RootElement.GetProperty("status").GetInt32());
        }

        var anonymousPost = await client.PostAsync(
            "/api/recipes",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPost.StatusCode);
        Assert.Equal("application/problem+json", anonymousPost.Content.Headers.ContentType?.MediaType);

        var login = await TestApi.LoginAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        var notFound = await client.GetAsync("/api/not-a-resource");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("application/problem+json", notFound.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await notFound.Content.ReadAsStringAsync()))
        {
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        }
    }

    [Fact]
    public async Task Http_requests_are_redirected_to_https()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient(https: false);

        var response = await client.GetAsync("/api/auth/session");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal("https", response.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task Credentialed_cors_allows_only_configured_origins()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        preflight.Headers.Add("Origin", TestApi.AllowedOrigin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type");
        var preflightResponse = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, preflightResponse.StatusCode);
        Assert.Equal(TestApi.AllowedOrigin, Assert.Single(preflightResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(preflightResponse.Headers.GetValues("Access-Control-Allow-Credentials")));

        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        allowedRequest.Headers.Add("Origin", TestApi.AllowedOrigin);
        var allowedResponse = await client.SendAsync(allowedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, allowedResponse.StatusCode);
        Assert.Equal(TestApi.AllowedOrigin, Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Credentials")));

        using var disallowedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        disallowedRequest.Headers.Add("Origin", "https://not-allowed.test");
        var disallowedResponse = await client.SendAsync(disallowedRequest);
        Assert.False(disallowedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Login_response_exposes_retry_after_header_to_allowed_origin()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await TestApi.LoginAsync(client, password: "wrong", forwardedFor: "198.51.100.20");
        }

        using var limitedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { password = "wrong" }),
        };
        limitedRequest.Headers.Add("Origin", TestApi.AllowedOrigin);
        limitedRequest.Headers.Add("X-Forwarded-For", "198.51.100.20");
        var limited = await client.SendAsync(limitedRequest);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        var exposed = limited.Headers.GetValues("Access-Control-Expose-Headers");
        Assert.Contains(exposed, value => value.Contains("Retry-After", StringComparison.OrdinalIgnoreCase));
    }
}
