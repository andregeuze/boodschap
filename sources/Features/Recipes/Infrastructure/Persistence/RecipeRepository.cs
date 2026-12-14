using Boodschap.Features.Recipes.Application;
using Boodschap.Features.Recipes.Domain;
using Microsoft.EntityFrameworkCore;

namespace Boodschap.Features.Recipes.Infrastructure.Persistence;

public sealed class RecipeRepository(IDbContextFactory<RecipesDbContext> factory) : IRecipeRepository
{
	public async Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await factory.CreateDbContextAsync(cancellationToken);
		return await db.Recipes.AsNoTracking().OrderBy(recipe => recipe.Title).ThenBy(recipe => recipe.Id)
			.Select(recipe => new RecipeSummaryResponse(recipe.Id, recipe.Title, recipe.Ingredients.Count))
			.ToArrayAsync(cancellationToken);
	}

	public async Task<Recipe?> GetRecipeAsync(int id, CancellationToken cancellationToken = default)
	{
		await using var db = await factory.CreateDbContextAsync(cancellationToken);
		return await db.Recipes.AsNoTracking().Include(recipe => recipe.Ingredients)
			.SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
	}

	public async Task<Recipe> CreateRecipeAsync(Recipe recipe, CancellationToken cancellationToken = default)
	{
		await using var db = await factory.CreateDbContextAsync(cancellationToken);
		db.Recipes.Add(recipe);
		await db.SaveChangesAsync(cancellationToken);
		return recipe;
	}

	public async Task<Recipe?> UpdateRecipeAsync(int id, Recipe recipe, CancellationToken cancellationToken = default)
	{
		await using var db = await factory.CreateDbContextAsync(cancellationToken);
		var saved = await db.Recipes.Include(value => value.Ingredients)
			.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
		if (saved is null)
		{
			return null;
		}

		saved.Title = recipe.Title;
		saved.Servings = recipe.Servings;
		saved.Instructions = recipe.Instructions;
		saved.PhotoContentType = recipe.PhotoContentType;
		saved.PhotoBytes = recipe.PhotoBytes;
		saved.Ingredients.Clear();
		saved.Ingredients.AddRange(recipe.Ingredients);
		await db.SaveChangesAsync(cancellationToken);
		return saved;
	}
}
