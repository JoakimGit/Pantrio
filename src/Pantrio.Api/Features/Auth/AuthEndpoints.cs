using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Pantrio.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/auth");

        auth.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithSummary("Sign in with the household password")
            .WithDescription(
                "On success, sets an HttpOnly, Secure, SameSite=None session cookie and returns 204 No Content. " +
                "Returns 429 Too Many Requests with a Retry-After header once the failure limit is reached.");

        auth.MapGet("/session", GetSession)
            .AllowAnonymous()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Check the current session")
            .WithDescription(
                "Returns 204 No Content when the request carries a valid session cookie, and 401 Unauthorized otherwise.");

        auth.MapPost("/logout", LogoutAsync)
            .AllowAnonymous()
            .WithSummary("Sign out")
            .WithDescription(
                "Revokes the current session, clears the session cookie, and always returns 204 No Content.");

        return endpoints;
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> LoginAsync(
        HttpContext context,
        LoginRequest? request,
        LoginRateLimiter rateLimiter,
        PasswordVerifier passwordVerifier,
        ISessionStore sessionStore,
        IOptions<AuthOptions> options)
    {
        var password = request?.Password;
        if (string.IsNullOrWhiteSpace(password))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["password"] = ["Password is required."],
            });
        }

        var clientKey = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (rateLimiter.GetRetryAfter(clientKey) is { } retryAfter)
        {
            var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            context.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            return TypedResults.Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Too many login attempts",
                detail: $"Try again in {retryAfterSeconds} seconds.");
        }

        if (!passwordVerifier.Verify(password))
        {
            rateLimiter.RecordFailure(clientKey);
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Invalid password");
        }

        rateLimiter.Reset(clientKey);
        var token = await sessionStore.CreateAsync(context.RequestAborted);
        SessionCookies.Append(context.Response, options.Value, token);
        return TypedResults.NoContent();
    }

    private static Results<NoContent, ProblemHttpResult> GetSession(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true
            ? TypedResults.NoContent()
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");

    private static async Task<NoContent> LogoutAsync(
        HttpContext context,
        ISessionStore sessionStore,
        IOptions<AuthOptions> options)
    {
        if (context.Request.Cookies.TryGetValue(options.Value.SessionCookieName, out var token) &&
            !string.IsNullOrEmpty(token))
        {
            await sessionStore.RevokeAsync(token, context.RequestAborted);
        }

        SessionCookies.Delete(context.Response, options.Value);
        return TypedResults.NoContent();
    }

    public sealed record LoginRequest(string? Password);
}
