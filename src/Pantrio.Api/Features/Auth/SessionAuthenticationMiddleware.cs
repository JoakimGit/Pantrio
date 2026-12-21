using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Pantrio.Api.Features.Auth;

public sealed class SessionAuthenticationMiddleware(RequestDelegate next, IOptions<AuthOptions> options)
{
    private const string AuthenticationType = "PantrioSession";
    private readonly AuthOptions _options = options.Value;

    public async Task InvokeAsync(HttpContext context, ISessionStore sessionStore)
    {
        if (IsCredentialEndpoint(context.Request))
        {
            await next(context);
            return;
        }

        if (context.Request.Cookies.TryGetValue(_options.SessionCookieName, out var token) &&
            !string.IsNullOrEmpty(token))
        {
            var session = await sessionStore.ValidateAsync(token, context.RequestAborted);
            if (session is not null)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, session.Id.ToString())],
                    AuthenticationType));
                SessionCookies.Append(context.Response, _options, token);
            }
        }

        await next(context);
    }

    private static bool IsCredentialEndpoint(HttpRequest request) =>
        HttpMethods.IsPost(request.Method) &&
        (request.Path.Equals("/api/auth/login") || request.Path.Equals("/api/auth/logout"));
}
