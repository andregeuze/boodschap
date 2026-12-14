using Boodschap.Features.Recipes.Domain;

namespace Boodschap.Features.Recipes.Application;

public interface IRecipeRepository
{
	Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default);
	Task<Recipe?> GetRecipeAsync(int id, CancellationToken cancellationToken = default);
	Task<Recipe> CreateRecipeAsync(Recipe recipe, CancellationToken cancellationToken = default);
	Task<Recipe?> UpdateRecipeAsync(int id, Recipe recipe, CancellationToken cancellationToken = default);
}
