using System.Net.Http.Json;
using System.Net;
using Boodschap.Features.Recipes.Application;

namespace Boodschap.Mobile;

public sealed class RecipeApiClient(HttpClient client) : IRecipeSearchService, IRecipeService
{
	public async Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default) =>
		await client.GetFromJsonAsync<RecipeSummaryResponse[]>("api/recipes", cancellationToken)
			?? throw new InvalidDataException("The recipe API returned no recipe list.");

	public async Task<RecipeResponse?> GetRecipeAsync(int id, CancellationToken cancellationToken = default)
	{
		using var response = await client.GetAsync($"api/recipes/{id}", cancellationToken);
		return await ReadRecipeAsync(response, cancellationToken);
	}

	public async Task<RecipeResponse> CreateRecipeAsync(SaveRecipeRequest request, CancellationToken cancellationToken = default)
	{
		using var response = await client.PostAsJsonAsync("api/recipes", request, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RecipeResponse>(cancellationToken)
			?? throw new InvalidDataException("The recipe API returned no saved recipe.");
	}

	public async Task<RecipeResponse?> UpdateRecipeAsync(int id, SaveRecipeRequest request, CancellationToken cancellationToken = default)
	{
		using var response = await client.PutAsJsonAsync($"api/recipes/{id}", request, cancellationToken);
		return await ReadRecipeAsync(response, cancellationToken);
	}

	private static async Task<RecipeResponse?> ReadRecipeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
	{
		if (response.StatusCode == HttpStatusCode.NotFound)
		{
			return null;
		}

		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RecipeResponse>(cancellationToken)
			?? throw new InvalidDataException("The recipe API returned no recipe.");
	}

	public async Task<IReadOnlyList<RecipeSuggestion>> SearchAsync(
		RecipeSearchRequest request, CancellationToken cancellationToken = default)
	{
		using var response = await client.PostAsJsonAsync("api/recipes/search", request, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RecipeSuggestion[]>(cancellationToken)
			?? throw new InvalidDataException("The recipe API returned no search results.");
	}
}
