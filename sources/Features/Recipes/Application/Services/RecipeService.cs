using Boodschap.Features.Recipes.Domain;

namespace Boodschap.Features.Recipes.Application;

public sealed class RecipeService(IRecipeRepository repository) : IRecipeService
{
	public Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default) =>
		repository.GetRecipesAsync(cancellationToken);

	public async Task<RecipeResponse?> GetRecipeAsync(int id, CancellationToken cancellationToken = default)
	{
		var recipe = await repository.GetRecipeAsync(id, cancellationToken);
		return recipe is null ? null : ToResponse(recipe);
	}

	public async Task<RecipeResponse> CreateRecipeAsync(SaveRecipeRequest request, CancellationToken cancellationToken = default) =>
		ToResponse(await repository.CreateRecipeAsync(ToRecipe(request), cancellationToken));

	public async Task<RecipeResponse?> UpdateRecipeAsync(int id, SaveRecipeRequest request, CancellationToken cancellationToken = default)
	{
		var updated = ToRecipe(request);
		if (request.Servings is null || request.Instructions is null)
		{
			var existing = await repository.GetRecipeAsync(id, cancellationToken);
			if (existing is null)
			{
				return null;
			}

			updated.Servings = request.Servings ?? existing.Servings;
			updated.Instructions = request.Instructions ?? existing.Instructions;
		}

		var recipe = await repository.UpdateRecipeAsync(id, updated, cancellationToken);
		return recipe is null ? null : ToResponse(recipe);
	}

	private static Recipe ToRecipe(SaveRecipeRequest request)
	{
		var errors = request.GetValidationErrors();
		if (errors.Count > 0)
		{
			throw new ArgumentException(string.Join(" ", errors.Values.SelectMany(messages => messages)), nameof(request));
		}

		return new Recipe
		{
			Title = request.Title.Trim(),
			Servings = request.Servings ?? 1,
			Instructions = request.Instructions ?? string.Empty,
			PhotoContentType = request.Photo?.ContentType,
			PhotoBytes = request.Photo?.Bytes,
			Ingredients = request.Ingredients.Select((ingredient, index) => new Ingredient
			{
				Name = ingredient.Name.Trim(),
				IsChecked = ingredient.IsChecked,
				Position = index
			}).ToList()
		};
	}

	private static RecipeResponse ToResponse(Recipe recipe) => new(
		recipe.Id,
		recipe.Title,
		recipe.Ingredients.OrderBy(ingredient => ingredient.Position)
			.Select(ingredient => new RecipeIngredient(ingredient.Id, ingredient.Name, ingredient.IsChecked)).ToArray(),
		recipe.PhotoBytes is not null && recipe.PhotoContentType is not null
			? new RecipePhoto(recipe.PhotoContentType, recipe.PhotoBytes)
			: null,
		recipe.Servings,
		recipe.Instructions);
}
