using System.Net;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class HealthEndpointHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Development_health_endpoints_are_anonymous()
    {
        await using var api = await TestApi.CreateAsync(sqlServer, environment: "Development");
        using var client = api.CreateClient();

        foreach (var path in new[] { "/health", "/alive" })
        {
            var response = await client.GetAsync(path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
