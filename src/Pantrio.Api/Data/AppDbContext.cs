using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Features.Auth;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Recipes;
using Pantrio.Api.Features.Tags;

namespace Pantrio.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<Ingredient> Ingredients => Set<Ingredient>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipeTag> RecipeTags => Set<RecipeTag>();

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

        modelBuilder.Entity<Ingredient>(ingredient =>
        {
            ingredient.ToTable("Ingredients");
            ingredient.HasKey(x => x.Id);
            ingredient.Property(x => x.Name).IsRequired().HasMaxLength(100);
            ingredient.Property(x => x.NormalizedName).IsRequired().HasMaxLength(100);
            ingredient.HasIndex(x => x.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<Tag>(tag =>
        {
            tag.ToTable("Tags");
            tag.HasKey(x => x.Id);
            tag.Property(x => x.Name).IsRequired().HasMaxLength(100);
            tag.Property(x => x.NormalizedName).IsRequired().HasMaxLength(100);
            tag.HasIndex(x => x.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.ToTable("Recipes");
            recipe.HasKey(x => x.Id);
            recipe.Property(x => x.Title).IsRequired();
        });

        modelBuilder.Entity<RecipeTag>(recipeTag =>
        {
            recipeTag.ToTable("RecipeTags");
            recipeTag.HasKey(x => new { x.RecipeId, x.TagId });
            recipeTag
                .HasOne(x => x.Recipe)
                .WithMany(recipe => recipe.RecipeTags)
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
            recipeTag
                .HasOne(x => x.Tag)
                .WithMany(tag => tag.RecipeTags)
                .HasForeignKey(x => x.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
