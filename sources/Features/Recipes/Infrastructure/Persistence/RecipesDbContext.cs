using Boodschap.Features.Recipes.Domain;
using Microsoft.EntityFrameworkCore;

namespace Boodschap.Features.Recipes.Infrastructure.Persistence;

public sealed class RecipesDbContext(DbContextOptions<RecipesDbContext> options) : DbContext(options)
{
	public const string MigrationsHistoryTableName = "__RecipesMigrationsHistory";

	public DbSet<Recipe> Recipes => Set<Recipe>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<Recipe>(entity =>
		{
			entity.ToTable("Recipes");
			entity.HasKey(recipe => recipe.Id);
			entity.Property(recipe => recipe.Title).HasMaxLength(120);
			entity.Property(recipe => recipe.Servings).HasDefaultValue(1);
			entity.Property(recipe => recipe.Instructions).HasMaxLength(10000).HasDefaultValue(string.Empty);
			entity.Property(recipe => recipe.PhotoContentType).HasMaxLength(20);
			entity.HasMany(recipe => recipe.Ingredients).WithOne()
				.HasForeignKey(ingredient => ingredient.RecipeId).OnDelete(DeleteBehavior.Cascade);
		});
		modelBuilder.Entity<Ingredient>(entity =>
		{
			entity.ToTable("RecipeIngredients");
			entity.HasKey(ingredient => ingredient.Id);
			entity.Property(ingredient => ingredient.Name).HasMaxLength(160);
			entity.HasIndex(ingredient => new { ingredient.RecipeId, ingredient.Position });
		});
	}
}
