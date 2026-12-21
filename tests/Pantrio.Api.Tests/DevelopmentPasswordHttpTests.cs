using System.Net;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class DevelopmentPasswordHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Development_plaintext_password_authenticates_when_no_hash_is_configured()
    {
        await using var api = await TestApi.CreateAsync(
            sqlServer,
            environment: "Development",
            includePasswordHash: false,
            settingsOverrides: new Dictionary<string, string?>
            {
                ["Auth:Password"] = TestApi.ValidPassword,
            });
        using var client = api.CreateClient();

        var response = await TestApi.LoginAsync(client);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Plaintext_password_is_rejected_outside_development()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestApi.CreateAsync(
                sqlServer,
                environment: "Production",
                includePasswordHash: false,
                settingsOverrides: new Dictionary<string, string?>
                {
                    ["Auth:Password"] = TestApi.ValidPassword,
                }));

        Assert.Contains("Auth:Password", exception.Message);
    }
}
