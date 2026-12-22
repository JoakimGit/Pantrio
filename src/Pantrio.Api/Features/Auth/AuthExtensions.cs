namespace Pantrio.Api.Features.Auth;

public static class AuthExtensions
{
    public static IHostApplicationBuilder AddAuth(this IHostApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment() &&
            !string.IsNullOrWhiteSpace(builder.Configuration["Auth:Password"]))
        {
            throw new InvalidOperationException(
                "Auth:Password is only supported in Development. Configure Auth:PasswordHash instead.");
        }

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

        return builder;
    }
}
