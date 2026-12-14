using System.Globalization;

namespace Boodschap.Features.Recipes.Application;

public sealed class RecipeDraft
{
	private readonly List<RecipeIngredient> ingredients = [];
	private int nextIngredientId = 1;

	public int? Id { get; private set; }
	public string Title { get; set; } = string.Empty;
	public string ServingsInput { get; set; } = "1";
	public string Instructions { get; set; } = string.Empty;
	public IReadOnlyList<RecipeIngredient> Ingredients => ingredients;

	public void Load(RecipeResponse recipe)
	{
		Id = recipe.Id;
		Title = recipe.Title;
		ServingsInput = recipe.Servings.ToString(CultureInfo.InvariantCulture);
		Instructions = recipe.Instructions;
		ingredients.Clear();
		ingredients.AddRange(recipe.Ingredients);
		nextIngredientId = ingredients.Count == 0 ? 1 : ingredients.Max(ingredient => ingredient.Id) + 1;
	}

	public SaveRecipeRequest CreateSaveRequest(RecipePhoto? photo) => new(
		Title, ingredients.ToArray(), photo,
		int.TryParse(ServingsInput, NumberStyles.None, CultureInfo.InvariantCulture, out var servings) ? servings : 0,
		Instructions);

	public AddIngredientResult AddIngredient(string? value)
	{
		var name = value?.Trim();
		if (string.IsNullOrEmpty(name))
		{
			return AddIngredientResult.Empty;
		}

		if (name.Length > SaveRecipeRequest.MaxIngredientLength)
		{
			return AddIngredientResult.TooLong;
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
	Duplicate,
	TooLong
}

/// <summary>An ingredient in the recipe editor or saved recipe response.</summary>
public sealed record RecipeIngredient(int Id, string Name, bool IsChecked = false);
