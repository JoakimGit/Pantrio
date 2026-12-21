using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Features.Auth;

namespace Pantrio.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuthSession>(session =>
        {
            session.ToTable("AuthSessions");
            session.HasKey(x => x.Id);
            session.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
            session.HasIndex(x => x.TokenHash).IsUnique();
            session.Property(x => x.CreatedAt).IsRequired();
            session.Property(x => x.LastSeenAt).IsRequired();
            session.Property(x => x.ExpiresAt).IsRequired();
            session.HasIndex(x => x.ExpiresAt);
        });
    }
}
