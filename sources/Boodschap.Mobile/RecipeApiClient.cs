using System.Net.Http.Json;
using Boodschap.Features.Recipes.Application;

namespace Boodschap.Mobile;

public sealed class RecipeApiClient(HttpClient client) : IRecipeSearchService
{
	public async Task<IReadOnlyList<RecipeSuggestion>> SearchAsync(
		RecipeSearchRequest request, CancellationToken cancellationToken = default)
	{
		using var response = await client.PostAsJsonAsync("api/recipes/search", request, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RecipeSuggestion[]>(cancellationToken)
			?? throw new InvalidDataException("The recipe API returned no search results.");
	}
}
