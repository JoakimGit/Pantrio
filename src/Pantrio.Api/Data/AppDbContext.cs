using Microsoft.EntityFrameworkCore;
using Pantrio.Api.Features.Auth;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Inventory;
using Pantrio.Api.Features.Recipes;
using Pantrio.Api.Features.Tags;

namespace Pantrio.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<Ingredient> Ingredients => Set<Ingredient>();

    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipePhoto> RecipePhotos => Set<RecipePhoto>();

    public DbSet<RecipeTag> RecipeTags => Set<RecipeTag>();

    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();

    public DbSet<RecipeStep> RecipeSteps => Set<RecipeStep>();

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

        modelBuilder.Entity<InventoryItem>(item =>
        {
            item.ToTable("InventoryItems");
            item.HasKey(x => x.Id);
            item.Property(x => x.Quantity).HasPrecision(18, 6);
            item.Property(x => x.Unit).IsRequired().HasMaxLength(20);
            item.Property(x => x.ExpirationKind).HasMaxLength(20);
            item.HasIndex(x => new { x.IngredientId, x.Unit, x.ExpirationDate, x.ExpirationKind })
                .IsUnique()
                .HasFilter(null);
            item
                .HasOne(x => x.Ingredient)
                .WithMany()
                .HasForeignKey(x => x.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);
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
            recipe.Property(x => x.Title).IsRequired().HasMaxLength(200);
            recipe.Property(x => x.Notes).HasMaxLength(4000);
            recipe.Property(x => x.CreatedAt).IsRequired();
            recipe.Property(x => x.UpdatedAt).IsRequired();
            recipe
                .HasOne(x => x.CoverPhoto)
                .WithMany()
                .HasForeignKey(x => x.CoverPhotoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RecipePhoto>(photo =>
        {
            photo.ToTable("RecipePhotos");
            photo.HasKey(x => x.Id);
            photo.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
            photo.Property(x => x.Data).IsRequired();
            photo.Property(x => x.CreatedAt).IsRequired();
        });

        modelBuilder.Entity<RecipeIngredient>(ingredient =>
        {
            ingredient.ToTable("RecipeIngredients");
            ingredient.HasKey(x => x.Id);
            ingredient.Property(x => x.Quantity).HasPrecision(18, 6);
            ingredient.Property(x => x.Unit).IsRequired().HasMaxLength(20);
            ingredient.Property(x => x.Note).HasMaxLength(500);
            ingredient.HasIndex(x => new { x.RecipeId, x.Position });
            ingredient
                .HasOne(x => x.Recipe)
                .WithMany(recipe => recipe.Ingredients)
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
            ingredient
                .HasOne(x => x.Ingredient)
                .WithMany()
                .HasForeignKey(x => x.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RecipeStep>(step =>
        {
            step.ToTable("RecipeSteps");
            step.HasKey(x => x.Id);
            step.Property(x => x.Instruction).IsRequired();
            step.HasIndex(x => new { x.RecipeId, x.Position });
            step
                .HasOne(x => x.Recipe)
                .WithMany(recipe => recipe.Steps)
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
            step
                .HasOne(x => x.Photo)
                .WithMany()
                .HasForeignKey(x => x.PhotoId)
                .OnDelete(DeleteBehavior.Restrict);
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
