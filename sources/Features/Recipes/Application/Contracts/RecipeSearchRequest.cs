namespace Boodschap.Features.Recipes.Application;

/// <summary>Ingredient names and meal category for a recipe suggestion.</summary>
public sealed record RecipeSearchRequest(
	IReadOnlyList<string> Ingredients,
	string? MealType,
	int MaxResults = 1);