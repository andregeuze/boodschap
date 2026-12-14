namespace Boodschap.Features.Recipes.Application;

public interface IRecipeShoppingListService
{
	Task<int> CreateAsync(RecipeResponse recipe, CancellationToken cancellationToken = default);
}
