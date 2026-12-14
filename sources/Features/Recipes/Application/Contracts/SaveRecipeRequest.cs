namespace Boodschap.Features.Recipes.Application;

/// <summary>The complete editable contents of a recipe to create or update.</summary>
public sealed record SaveRecipeRequest(
	string Title, IReadOnlyList<RecipeIngredient> Ingredients, RecipePhoto? Photo,
	int? Servings = null, string? Instructions = null)
{
	public const int MaxTitleLength = 120;
	public const int MaxIngredientLength = 160;
	public const int MaxInstructionsLength = 10000;
	public const int MaxServings = 100;

	public Dictionary<string, string[]> GetValidationErrors()
	{
		var errors = new Dictionary<string, string[]>();
		if (string.IsNullOrWhiteSpace(Title) || Title.Trim().Length > MaxTitleLength)
		{
			errors[nameof(Title)] = ["A title of at most 120 characters is required."];
		}

		if (Ingredients is null || Ingredients.Any(ingredient => ingredient is null
			|| string.IsNullOrWhiteSpace(ingredient.Name) || ingredient.Name.Trim().Length > MaxIngredientLength))
		{
			errors[nameof(Ingredients)] = ["Ingredients must have nonblank names of at most 160 characters."];
		}
		else if (Ingredients.Select(ingredient => ingredient.Name.Trim())
			.Distinct(StringComparer.CurrentCultureIgnoreCase).Count() != Ingredients.Count)
		{
			errors[nameof(Ingredients)] = ["Ingredient names must be unique."];
		}

		if (Photo is not null && (Photo.ContentType is not ("image/jpeg" or "image/png" or "image/webp")
			|| Photo.Bytes is not { Length: > 0 and <= RecipePhoto.MaxBytes }))
		{
			errors[nameof(Photo)] = ["Choose a JPG, PNG, or WebP photo of at most 5 MB."];
		}

		if (Servings is < 1 or > MaxServings)
		{
			errors[nameof(Servings)] = ["Servings must be between 1 and 100."];
		}

		if (Instructions is { Length: > MaxInstructionsLength })
		{
			errors[nameof(Instructions)] = ["Instructions must be at most 10000 characters."];
		}

		return errors;
	}
}
