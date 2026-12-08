using System.Net.Http.Headers;
using System.Net.Http.Json;
using Boodschap.Features.Nutrition.Application;

namespace Boodschap.Mobile;

public sealed class NutritionApiClient(HttpClient client)
{
	public async Task<FoodSummaryResponse[]> GetFoodsAsync(CancellationToken cancellationToken) =>
		await client.GetFromJsonAsync<FoodSummaryResponse[]>("api/nutrition/foods", cancellationToken)
			?? throw new InvalidDataException("The nutrition API returned no catalog.");

	public async Task<FoodPageResponse> GetFoodPageAsync(int page, CancellationToken cancellationToken) =>
		await client.GetFromJsonAsync<FoodPageResponse>($"api/nutrition/foods/page?page={page}", cancellationToken)
			?? throw new InvalidDataException("The nutrition API returned no food page.");

	public async Task<FoodImportResult> ImportAsync(FileResult file, CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "api/nutrition/import");
		request.Options.Set(AuthenticatedHttpMessageHandler.ReopenContentStream, file.OpenReadAsync);
		request.Content = new StreamContent(await file.OpenReadAsync());
		request.Content.Headers.ContentType = new MediaTypeHeaderValue("text/csv");

		using var response = await client.SendAsync(request, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<FoodImportResult>(cancellationToken)
			?? throw new InvalidDataException("The nutrition API returned no import result.");
	}
}
