using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class SessionHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Session_without_or_with_invalid_cookie_returns_401_problem_details()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymous = await client.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);
        using (var problem = JsonDocument.Parse(await anonymous.Content.ReadAsStringAsync()))
        {
            Assert.Equal(401, problem.RootElement.GetProperty("status").GetInt32());
        }

        using var invalidRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        invalidRequest.Headers.Add("Cookie", $"{TestApi.SessionCookieName}=not-a-real-session");
        var invalid = await client.SendAsync(invalidRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Logout_invalidates_session_clears_cookie_and_always_returns_204()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient(handleCookies: false);

        var login = await TestApi.LoginAsync(client);
        var cookie = TestApi.GetSessionCookieValue(login);

        using (var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout"))
        {
            logoutRequest.Headers.Add("Cookie", $"{TestApi.SessionCookieName}={cookie}");
            var logout = await client.SendAsync(logoutRequest);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            var cleared = Assert.Single(logout.Headers.GetValues("Set-Cookie"));
            Assert.StartsWith($"{TestApi.SessionCookieName}=;", cleared);
            Assert.Contains("expires=thu, 01 jan 1970", cleared, StringComparison.OrdinalIgnoreCase);
        }

        using (var afterLogout = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session"))
        {
            afterLogout.Headers.Add("Cookie", $"{TestApi.SessionCookieName}={cookie}");
            var session = await client.SendAsync(afterLogout);
            Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
        }

        var anonymousLogout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, anonymousLogout.StatusCode);

        using var invalidLogoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        invalidLogoutRequest.Headers.Add("Cookie", $"{TestApi.SessionCookieName}=bogus");
        var invalidLogout = await client.SendAsync(invalidLogoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, invalidLogout.StatusCode);
    }

    [Fact]
    public async Task Session_survives_api_restart()
    {
        var database = $"pantrio_{Guid.NewGuid():N}";
        string cookie;

        await using (var first = await TestApi.CreateAsync(sqlServer, databaseName: database))
        {
            using var client = first.CreateClient(handleCookies: false);
            var login = await TestApi.LoginAsync(client);
            cookie = TestApi.GetSessionCookieValue(login);
        }

        await using var restarted = await TestApi.CreateAsync(sqlServer, databaseName: database);
        using var restartedClient = restarted.CreateClient(handleCookies: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        request.Headers.Add("Cookie", $"{TestApi.SessionCookieName}={cookie}");

        var response = await restartedClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Session_expiry_is_thirty_day_sliding()
    {
        var time = new FakeTimeProvider(TestApi.StartTime);
        await using var api = await TestApi.CreateAsync(sqlServer, time);
        using var client = api.CreateClient(handleCookies: false);

        var login = await TestApi.LoginAsync(client);
        var cookie = TestApi.GetSessionCookieValue(login);

        async Task<HttpResponseMessage> GetSessionAsync()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
            request.Headers.Add("Cookie", $"{TestApi.SessionCookieName}={cookie}");
            return await client.SendAsync(request);
        }

        time.Advance(TimeSpan.FromDays(20));
        var firstUse = await GetSessionAsync();
        Assert.Equal(HttpStatusCode.NoContent, firstUse.StatusCode);
        var refreshed = Assert.Single(firstUse.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{TestApi.SessionCookieName}={cookie}", refreshed);
        Assert.Contains("max-age=2592000", refreshed, StringComparison.OrdinalIgnoreCase);

        // 40 days after login, but only 20 days after the previous use.
        time.Advance(TimeSpan.FromDays(20));
        var secondUse = await GetSessionAsync();
        Assert.Equal(HttpStatusCode.NoContent, secondUse.StatusCode);

        time.Advance(TimeSpan.FromDays(31));
        var expired = await GetSessionAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task Unhandled_failure_returns_500_problem_details_without_internals()
    {
        await using var api = await TestApi.CreateAsync(
            sqlServer,
            configureServices: services =>
            {
                services.AddScoped<Pantrio.Api.Features.Auth.ISessionStore, ThrowingSessionStore>();
            });
        using var client = api.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        request.Headers.Add("Cookie", $"{TestApi.SessionCookieName}=anything");
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(500, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("ThrowingSessionStore", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exception", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" at ", body, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ThrowingSessionStore : Pantrio.Api.Features.Auth.ISessionStore
    {
        public Task<string> CreateAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated storage failure.");

        public Task<Pantrio.Api.Features.Auth.AuthSession?> ValidateAsync(string token, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated storage failure.");

        public Task RevokeAsync(string token, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated storage failure.");
    }
}
