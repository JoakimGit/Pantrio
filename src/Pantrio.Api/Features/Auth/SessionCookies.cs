namespace Pantrio.Api.Features.Auth;

public static class SessionCookies
{
    public static CookieOptions BuildOptions(AuthOptions options) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.None,
        Path = "/",
        MaxAge = TimeSpan.FromDays(options.SessionLifetimeDays),
        IsEssential = true,
    };

    public static void Append(HttpResponse response, AuthOptions options, string token) =>
        response.Cookies.Append(options.SessionCookieName, token, BuildOptions(options));

    public static void Delete(HttpResponse response, AuthOptions options) =>
        response.Cookies.Delete(options.SessionCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Path = "/",
        });
}
