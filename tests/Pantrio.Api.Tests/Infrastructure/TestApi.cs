using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Pantrio.Api.Tests.Infrastructure;

public sealed class TestApi : IAsyncDisposable
{
    public const string ValidPassword = "correct horse battery staple";
    public const string AllowedOrigin = "https://spa.test";
    public const string SessionCookieName = "pantrio_session";

    public static readonly DateTimeOffset StartTime = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly WebApplicationFactory<Program> _factory;

    private TestApi(WebApplicationFactory<Program> factory, FakeTimeProvider timeProvider)
    {
        _factory = factory;
        Time = timeProvider;
    }

    public FakeTimeProvider Time { get; }

    public WebApplicationFactory<Program> Factory => _factory;

    public static string HashPassword(string password) =>
        new PasswordHasher<object>().HashPassword(new object(), password);

    public static async Task<TestApi> CreateAsync(
        SqlServerFixture sqlServer,
        FakeTimeProvider? timeProvider = null,
        string? databaseName = null,
        Action<IServiceCollection>? configureServices = null,
        string environment = "Production",
        bool includePasswordHash = true,
        IReadOnlyDictionary<string, string?>? settingsOverrides = null)
    {
        var database = databaseName ?? $"pantrio_{Guid.NewGuid():N}";
        var connectionString = sqlServer.ConnectionStringFor(database);
        var time = timeProvider ?? new FakeTimeProvider(StartTime);
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:pantrio"] = connectionString,
            ["Cors:AllowedOrigins:0"] = AllowedOrigin,
            ["HTTPS_PORT"] = "443",
        };
        if (includePasswordHash)
        {
            settings["Auth:PasswordHash"] = HashPassword(ValidPassword);
        }
        if (settingsOverrides is not null)
        {
            foreach (var (key, value) in settingsOverrides)
            {
                settings[key] = value;
            }
        }

        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                foreach (var (key, value) in settings)
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton<TimeProvider>(time);
                    configureServices?.Invoke(services);
                });
            });

        var api = new TestApi(factory, time);
        using var client = api.CreateClient();
        // Trigger host startup (and migrations) before returning.
        await client.GetAsync("/api/auth/session");
        return api;
    }

    public HttpClient CreateClient(bool https = true, bool handleCookies = true)
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(https ? "https://localhost" : "http://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = handleCookies,
        });
    }

    public static Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string? password = ValidPassword,
        string? forwardedFor = "203.0.113.10")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { password }),
        };
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }
        return client.SendAsync(request);
    }

    public static string GetSessionCookieValue(HttpResponseMessage response)
    {
        var setCookie = response.Headers
            .GetValues("Set-Cookie")
            .Single(header => header.StartsWith($"{SessionCookieName}=", StringComparison.Ordinal));
        var value = setCookie.Split(';')[0][(SessionCookieName.Length + 1)..];
        Assert.NotEmpty(value);
        return value;
    }

    public static async Task<string> ReadProblemAsync(HttpResponseMessage response)
    {
        return await response.Content.ReadAsStringAsync();
    }

    public static JsonDocument ParseJson(string json) => JsonDocument.Parse(json);

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
    }
}
