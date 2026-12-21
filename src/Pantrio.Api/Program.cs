using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Auth;
using Pantrio.Api.Infrastructure;
using Scalar.AspNetCore;

if (args is ["hash-password", var plaintext] && !string.IsNullOrEmpty(plaintext))
{
    Console.WriteLine(PasswordVerifier.HashPassword(plaintext));
    return;
}

if (args is ["hash-password", ..])
{
    Console.Error.WriteLine("Usage: dotnet run --project src/Pantrio.Api -- hash-password <password>");
    Environment.ExitCode = 1;
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

if (!builder.Environment.IsDevelopment() &&
    !string.IsNullOrWhiteSpace(builder.Configuration["Auth:Password"]))
{
    throw new InvalidOperationException(
        "Auth:Password is only supported in Development. Configure Auth:PasswordHash instead.");
}

builder.AddSqlServerDbContext<AppDbContext>("pantrio");

builder.Services
    .AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    .Configure<IHostEnvironment>((options, environment) =>
    {
        if (string.IsNullOrWhiteSpace(options.PasswordHash) &&
            environment.IsDevelopment() &&
            !string.IsNullOrWhiteSpace(options.Password))
        {
            options.PasswordHash = PasswordVerifier.HashPassword(options.Password);
        }
    })
    .Validate(o => !string.IsNullOrWhiteSpace(o.PasswordHash), "Auth:PasswordHash must be configured.")
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.SessionCookieName) &&
             o.SessionLifetimeDays > 0 &&
             o.MaxLoginFailures > 0 &&
             o.FailureWindowMinutes > 0,
        "Auth options are invalid.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PasswordVerifier>();
builder.Services.AddSingleton<LoginRateLimiter>();
builder.Services.AddScoped<ISessionStore, SessionStore>();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationMiddlewareResultHandler>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowCredentials()
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders("Retry-After");
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
};
forwardedHeaders.KnownProxies.Clear();
forwardedHeaders.KnownIPNetworks.Clear();

app.UseForwardedHeaders(forwardedHeaders);

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        await TypedResults.Problem(
            statusCode: StatusCodes.Status500InternalServerError,
            title: "An unexpected error occurred.")
            .ExecuteAsync(context);
    });
});

app.UseHttpsRedirection();
app.UseCors();
app.UseMiddleware<SessionAuthenticationMiddleware>();
app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
app.MapFallback("/api/{**slug}", () => TypedResults.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Not Found"))
    .RequireAuthorization();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.Run();