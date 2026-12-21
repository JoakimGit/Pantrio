using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pantrio.Api.Data;

namespace Pantrio.Api.Features.Auth;

public sealed class SessionStore(
    AppDbContext db,
    TimeProvider timeProvider,
    IOptions<AuthOptions> options) : ISessionStore
{
    private readonly AuthOptions _options = options.Value;

    public async Task<string> CreateAsync(CancellationToken cancellationToken)
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = timeProvider.GetUtcNow();

        await db.AuthSessions
            .Where(session => session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        db.AuthSessions.Add(new AuthSession
        {
            Id = Guid.NewGuid(),
            TokenHash = HashToken(token),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.AddDays(_options.SessionLifetimeDays),
        });
        await db.SaveChangesAsync(cancellationToken);

        return token;
    }

    public async Task<AuthSession?> ValidateAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(token);
        var session = await db.AuthSessions
            .SingleOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, cancellationToken);

        if (session is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        if (session.ExpiresAt <= now)
        {
            db.AuthSessions.Remove(session);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        session.LastSeenAt = now;
        session.ExpiresAt = now.AddDays(_options.SessionLifetimeDays);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task RevokeAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(token);
        await db.AuthSessions
            .Where(session => session.TokenHash == tokenHash)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
