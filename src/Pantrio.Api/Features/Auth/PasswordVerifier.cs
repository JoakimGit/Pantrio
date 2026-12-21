using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Pantrio.Api.Features.Auth;

public sealed class PasswordVerifier(IOptions<AuthOptions> options)
{
    private readonly PasswordHasher<object> _hasher = new();
    private readonly object _owner = new();
    private readonly string _passwordHash = options.Value.PasswordHash;

    public bool Verify(string password)
    {
        var result = _hasher.VerifyHashedPassword(_owner, _passwordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public static string HashPassword(string password) =>
        new PasswordHasher<object>().HashPassword(new object(), password);
}
