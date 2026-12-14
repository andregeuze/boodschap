namespace Boodschap.Features.Recipes.Application;

/// <summary>A saved recipe including its ordered ingredients, optional photo, servings, and instructions.</summary>
public sealed record RecipeResponse(
	int Id, string Title, IReadOnlyList<RecipeIngredient> Ingredients, RecipePhoto? Photo,
	int Servings = 1, string Instructions = "");

/// <summary>A saved recipe without its photo payload.</summary>
public sealed record RecipeSummaryResponse(int Id, string Title, int IngredientCount);
