namespace Pantrio.Api.Features.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// Development-only plaintext password used when <see cref="PasswordHash"/> is not configured.
    /// Hashed at startup and rejected outside the Development environment.
    /// </summary>
    public string? Password { get; set; }

    public string SessionCookieName { get; set; } = "pantrio_session";

    public int SessionLifetimeDays { get; set; } = 30;

    public int MaxLoginFailures { get; set; } = 10;

    public int FailureWindowMinutes { get; set; } = 15;
}
