using System.Text.Json;
using Pantrio.Api.Data;
using Pantrio.Api.Features.Auth;
using Pantrio.Api.Infrastructure;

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
builder.AddSqlServerDbContext<AppDbContext>("pantrio");
builder.AddAuth();
builder.AddApiCors();
builder.AddApiAuthorization();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.AddValidation();
builder.Services.AddOpenApi();

var app = builder.Build();

await app.MigrateDatabaseAsync();

app.UseForwardedHeadersFromProxies();
app.UseProblemDetailsExceptionHandler();
app.UseHttpsRedirection();
app.UseCors();
app.UseMiddleware<SessionAuthenticationMiddleware>();
app.UseAuthorization();

app.MapApiEndpoints();

app.Run();