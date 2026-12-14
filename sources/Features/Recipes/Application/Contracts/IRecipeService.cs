namespace Boodschap.Features.Recipes.Application;

public interface IRecipeService
{
	Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default);
	Task<RecipeResponse?> GetRecipeAsync(int id, CancellationToken cancellationToken = default);
	Task<RecipeResponse> CreateRecipeAsync(SaveRecipeRequest request, CancellationToken cancellationToken = default);
	Task<RecipeResponse?> UpdateRecipeAsync(int id, SaveRecipeRequest request, CancellationToken cancellationToken = default);
}
