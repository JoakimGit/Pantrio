namespace Pantrio.Api.Features.Auth;

public interface ISessionStore
{
    Task<string> CreateAsync(CancellationToken cancellationToken);

    Task<AuthSession?> ValidateAsync(string token, CancellationToken cancellationToken);

    Task RevokeAsync(string token, CancellationToken cancellationToken);
}
