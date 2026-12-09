namespace Boodschap.Features.Recipes.Application;

public sealed class RecipeDraft
{
	private readonly List<RecipeIngredient> ingredients = [];
	private int nextIngredientId = 1;

	public string Title { get; set; } = string.Empty;
	public IReadOnlyList<RecipeIngredient> Ingredients => ingredients;

	public AddIngredientResult AddIngredient(string? value)
	{
		var name = value?.Trim();
		if (string.IsNullOrEmpty(name))
		{
			return AddIngredientResult.Empty;
		}

		if (ingredients.Any(ingredient => string.Equals(ingredient.Name, name, StringComparison.CurrentCultureIgnoreCase)))
		{
			return AddIngredientResult.Duplicate;
		}

		ingredients.Add(new RecipeIngredient(nextIngredientId++, name));
		return AddIngredientResult.Added;
	}

	public void ToggleIngredient(int id)
	{
		var index = ingredients.FindIndex(ingredient => ingredient.Id == id);
		if (index >= 0)
		{
			ingredients[index] = ingredients[index] with { IsChecked = !ingredients[index].IsChecked };
		}
	}

	public void RemoveIngredient(int id) => ingredients.RemoveAll(ingredient => ingredient.Id == id);
}

public enum AddIngredientResult
{
	Added,
	Empty,
	Duplicate
}

public sealed record RecipeIngredient(int Id, string Name, bool IsChecked = false);
