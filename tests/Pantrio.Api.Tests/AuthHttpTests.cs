using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class AuthHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Login_with_valid_password_returns_204_and_sets_opaque_session_cookie()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient(handleCookies: false);

        var response = await TestApi.LoginAsync(client);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());

        var setCookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{TestApi.SessionCookieName}=", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=2592000", setCookie, StringComparison.OrdinalIgnoreCase);

        var cookieValue = setCookie.Split(';')[0][(TestApi.SessionCookieName.Length + 1)..];
        Assert.NotEmpty(cookieValue);
        Assert.DoesNotContain(TestApi.ValidPassword, cookieValue, StringComparison.OrdinalIgnoreCase);

        using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        sessionRequest.Headers.Add("Cookie", $"{TestApi.SessionCookieName}={cookieValue}");
        var sessionResponse = await client.SendAsync(sessionRequest);
        Assert.Equal(HttpStatusCode.NoContent, sessionResponse.StatusCode);
    }

    [Fact]
    public async Task Login_with_missing_or_blank_password_returns_400_problem_details()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        foreach (var body in new[] { "{}", "{\"password\":\"   \"}", "{\"password\":null}" })
        {
            var response = await client.PostAsync(
                "/api/auth/login",
                new StringContent(body, Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
            var errors = problem.RootElement.GetProperty("errors");
            Assert.True(errors.TryGetProperty("password", out var passwordErrors));
            Assert.NotEmpty(passwordErrors.EnumerateArray());
        }
    }

    [Fact]
    public async Task Login_with_malformed_json_returns_400_problem_details_without_internals()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var response = await client.PostAsync(
            "/api/auth/login",
            new StringContent("{not-json", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("exception", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_with_invalid_password_returns_401_problem_details()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var response = await TestApi.LoginAsync(client, password: "wrong password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, problem.RootElement.GetProperty("status").GetInt32());
    }
}
