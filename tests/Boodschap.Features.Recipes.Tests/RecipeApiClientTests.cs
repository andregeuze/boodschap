using System.Net;
using System.Net.Http.Json;
using Boodschap.Features.Recipes.Application;
using Boodschap.Mobile;

namespace Boodschap.Features.Recipes.Tests;

public sealed class RecipeApiClientTests
{
	[Fact]
	public async Task CreateAndUpdate_SendTheCompleteRecipeToTheExpectedEndpoint()
	{
		var photo = new RecipePhoto("image/png", [1, 2]);
		var request = new SaveRecipeRequest("Soep", [new(1, "Ui", true)], photo, 4, "Snijd de ui.\nKook de soep.");
		var methods = new List<HttpMethod>();
		using var http = new HttpClient(new Handler(async message =>
		{
			methods.Add(message.Method);
			Assert.Equal(message.Method == HttpMethod.Post ? "/api/recipes" : "/api/recipes/7", message.RequestUri!.AbsolutePath);
			var body = await message.Content!.ReadFromJsonAsync<SaveRecipeRequest>();
			Assert.Equal(request.Title, body!.Title);
			Assert.Equal(request.Ingredients, body.Ingredients);
			Assert.Equal(photo.Bytes, body.Photo!.Bytes);
			Assert.Equal(request.Servings, body.Servings);
			Assert.Equal(request.Instructions, body.Instructions);
			return new HttpResponseMessage(message.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK)
			{
				Content = JsonContent.Create(new RecipeResponse(7, body.Title, body.Ingredients, body.Photo,
					body.Servings!.Value, body.Instructions!))
			};
		})) { BaseAddress = new Uri("http://localhost") };
		var client = new RecipeApiClient(http);

		var created = await client.CreateRecipeAsync(request);
		Assert.Equal(7, created.Id);
		Assert.Equal(4, created.Servings);
		Assert.Equal(request.Instructions, created.Instructions);
		Assert.Equal(7, (await client.UpdateRecipeAsync(7, request))!.Id);
		Assert.Equal([HttpMethod.Post, HttpMethod.Put], methods);
	}

	[Fact]
	public async Task MissingRecipe_IsDistinctFromStorageOrInvalidResponseFailures()
	{
		using var http = new HttpClient(new Handler(message => Task.FromResult(
			message.RequestUri!.AbsolutePath.EndsWith("/404", StringComparison.Ordinal)
				? new HttpResponseMessage(HttpStatusCode.NotFound)
				: message.RequestUri.AbsolutePath.EndsWith("/500", StringComparison.Ordinal)
					? new HttpResponseMessage(HttpStatusCode.InternalServerError)
					: new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create<RecipeResponse?>(null) })))
		{ BaseAddress = new Uri("http://localhost") };
		var client = new RecipeApiClient(http);

		Assert.Null(await client.GetRecipeAsync(404));
		await Assert.ThrowsAsync<HttpRequestException>(() => client.GetRecipeAsync(500));
		await Assert.ThrowsAsync<InvalidDataException>(() => client.GetRecipeAsync(200));
	}

	private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
	}
}
