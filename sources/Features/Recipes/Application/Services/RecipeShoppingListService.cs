using Boodschap.Features.ShoppingLists.Application;

namespace Boodschap.Features.Recipes.Application;

public sealed class RecipeShoppingListService(IShoppingListService shoppingLists) : IRecipeShoppingListService
{
	public async Task<int> CreateAsync(RecipeResponse recipe, CancellationToken cancellationToken = default)
	{
		var items = recipe.Ingredients.Where(ingredient => !ingredient.IsChecked)
			.Select(ingredient => ingredient.Name).ToArray();
		var list = await shoppingLists.CreateListWithItemsAsync(recipe.Title, string.Empty, items, cancellationToken);
		return list.Id;
	}
}
