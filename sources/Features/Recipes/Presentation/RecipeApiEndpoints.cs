using System.Text.Json;
using Boodschap.Features.Recipes.Application;
using Boodschap.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Boodschap.Features.Recipes.Presentation;

public static class RecipeApiEndpoints
{
	public static void MapRecipeApiEndpoints(this IEndpointRouteBuilder endpoints)
	{
		var group = endpoints.MapGroup("/api/recipes")
			.WithTags("Recipes")
			.RequireAuthorization(new AuthorizationPolicyBuilder(ApiAuthenticationDefaults.BearerScheme)
				.RequireAuthenticatedUser()
				.Build());

		group.MapPost("/search", SearchAsync)
			.WithName("SearchRecipes")
			.WithSummary("Suggests a recipe using the supplied ingredients and meal category.")
			.Produces(StatusCodes.Status401Unauthorized)
			.ProducesValidationProblem()
			.ProducesProblem(StatusCodes.Status502BadGateway)
			.ProducesProblem(StatusCodes.Status503ServiceUnavailable)
			.ProducesProblem(StatusCodes.Status504GatewayTimeout);
	}

	private static async Task<Results<Ok<IReadOnlyList<RecipeSuggestion>>, ValidationProblem, ProblemHttpResult>> SearchAsync(
		RecipeSearchRequest request,
		IRecipeSearchService recipes,
		ILogger<RecipeApiLog> logger,
		CancellationToken cancellationToken)
	{
		if (request.Ingredients is not { Count: > 0 } || request.Ingredients.Any(string.IsNullOrWhiteSpace))
		{
			return TypedResults.ValidationProblem(new Dictionary<string, string[]>
			{
				[nameof(request.Ingredients)] = ["At least one nonblank ingredient is required."]
			});
		}

		if (request.MealType is not (null or "dinner" or "lunch") || request.MaxResults != 1)
		{
			return TypedResults.ValidationProblem(new Dictionary<string, string[]>
			{
				[nameof(request.MealType)] = ["Choose dinner, lunch, or no meal type and request one recipe."]
			});
		}

		try
		{
			return TypedResults.Ok(await recipes.SearchAsync(request, cancellationToken));
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogWarning("The recipe search service timed out.");
			return TypedResults.Problem(statusCode: StatusCodes.Status504GatewayTimeout);
		}
		catch (InvalidOperationException)
		{
			logger.LogWarning("The recipe search service is unavailable. Check the webhook configuration.");
			return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable);
		}
		catch (Exception exception) when (exception is HttpRequestException or JsonException)
		{
			logger.LogWarning("The recipe search webhook failed or returned invalid data.");
			return TypedResults.Problem(statusCode: StatusCodes.Status502BadGateway);
		}
	}

	private sealed class RecipeApiLog;
}
