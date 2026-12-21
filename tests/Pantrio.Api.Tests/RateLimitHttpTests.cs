using System.Net;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class RateLimitHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Ten_failed_attempts_from_one_ip_returns_429_with_retry_after()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        for (var attempt = 1; attempt <= 10; attempt++)
        {
            var failed = await TestApi.LoginAsync(client, password: "wrong", forwardedFor: "198.51.100.1");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var limited = await TestApi.LoginAsync(client, forwardedFor: "198.51.100.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
        var retryAfter = Assert.Single(limited.Headers.GetValues("Retry-After"));
        Assert.Equal("900", retryAfter);
        using var problem = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        Assert.Equal(429, problem.RootElement.GetProperty("status").GetInt32());

        var otherIp = await TestApi.LoginAsync(client, forwardedFor: "198.51.100.2");
        Assert.Equal(HttpStatusCode.NoContent, otherIp.StatusCode);
    }

    [Fact]
    public async Task Successful_login_resets_failed_attempts()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        const string ip = "198.51.100.3";

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client, forwardedFor: ip)).StatusCode);

        for (var attempt = 0; attempt < 10; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip)).StatusCode);
    }

    [Fact]
    public async Task Rate_limit_expires_after_fifteen_minutes()
    {
        var time = new FakeTimeProvider(TestApi.StartTime);
        await using var api = await TestApi.CreateAsync(sqlServer, time);
        using var client = api.CreateClient();
        const string ip = "198.51.100.4";

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await TestApi.LoginAsync(client, forwardedFor: ip)).StatusCode);

        time.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client, forwardedFor: ip)).StatusCode);
    }

    [Fact]
    public async Task Blank_password_validation_failures_do_not_count_toward_rate_limit()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        const string ip = "198.51.100.5";

        for (var attempt = 0; attempt < 12; attempt++)
        {
            var response = await TestApi.LoginAsync(client, password: "  ", forwardedFor: ip);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client, forwardedFor: ip)).StatusCode);
    }

    [Fact]
    public async Task Rate_limit_uses_forwarded_client_ip()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        const string ip = "198.51.100.6";

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip);
        }

        var limited = await TestApi.LoginAsync(client, password: "wrong", forwardedFor: ip);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);

        var differentForwardedIp = await TestApi.LoginAsync(client, forwardedFor: "198.51.100.7");
        Assert.Equal(HttpStatusCode.NoContent, differentForwardedIp.StatusCode);
    }
}
