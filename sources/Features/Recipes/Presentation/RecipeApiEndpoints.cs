using System.Text.Json;
using Boodschap.Features.Recipes.Application;
using Boodschap.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Boodschap.Features.Recipes.Presentation;

public static class RecipeApiEndpoints
{
	public static void MapRecipeApiEndpoints(this IEndpointRouteBuilder endpoints)
	{
		var group = endpoints.MapGroup("/api/recipes")
			.WithTags("Recipes")
			.RequireAuthorization(new AuthorizationPolicyBuilder(ApiAuthenticationDefaults.BearerScheme)
				.RequireAuthenticatedUser()
				.Build())
			.AddEndpointFilter(async (context, next) =>
			{
				try
				{
					return await next(context);
				}
				catch (Exception exception) when (exception is SqliteException or DbUpdateException)
				{
					context.HttpContext.RequestServices.GetRequiredService<ILogger<RecipeApiLog>>()
						.LogError(exception, "Recipe storage is unavailable.");
					return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable);
				}
			})
			.ProducesProblem(StatusCodes.Status503ServiceUnavailable);

		group.MapGet("/", async (IRecipeService service, CancellationToken cancellationToken) =>
			TypedResults.Ok(await service.GetRecipesAsync(cancellationToken)))
			.WithName("GetRecipes").WithSummary("Lists saved recipes without their photo payloads.")
			.WithDescription("Returns titles and ingredient counts for the saved recipe overview.")
			.Produces(StatusCodes.Status401Unauthorized);
		group.MapGet("/{id:int}", async Task<Results<Ok<RecipeResponse>, NotFound>> (
			int id, IRecipeService service, CancellationToken cancellationToken) =>
		{
			var recipe = await service.GetRecipeAsync(id, cancellationToken);
			return recipe is null ? TypedResults.NotFound() : TypedResults.Ok(recipe);
		}).WithName("GetRecipe").WithSummary("Loads a saved recipe for editing.")
			.WithDescription("Returns the title, ordered ingredients with check states, optional photo, servings, and cooking instructions.")
			.Produces(StatusCodes.Status401Unauthorized);
		group.MapPost("/", async Task<Results<Created<RecipeResponse>, ValidationProblem>> (
			SaveRecipeRequest request, IRecipeService service, CancellationToken cancellationToken) =>
		{
			var errors = request.GetValidationErrors();
			if (errors.Count > 0)
			{
				return TypedResults.ValidationProblem(errors);
			}

			var recipe = await service.CreateRecipeAsync(request, cancellationToken);
			return TypedResults.Created($"/api/recipes/{recipe.Id}", recipe);
		}).WithName("CreateRecipe").WithSummary("Saves a recipe with ingredients, photo, servings, and cooking instructions.")
			.WithDescription("Validates the complete recipe before saving it atomically and returning its resource location.")
			.Produces(StatusCodes.Status401Unauthorized);
		group.MapPut("/{id:int}", async Task<Results<Ok<RecipeResponse>, NotFound, ValidationProblem>> (
			int id, SaveRecipeRequest request, IRecipeService service, CancellationToken cancellationToken) =>
		{
			var errors = request.GetValidationErrors();
			if (errors.Count > 0)
			{
				return TypedResults.ValidationProblem(errors);
			}

			var recipe = await service.UpdateRecipeAsync(id, request, cancellationToken);
			return recipe is null ? TypedResults.NotFound() : TypedResults.Ok(recipe);
		}).WithName("UpdateRecipe").WithSummary("Replaces the editable contents of a saved recipe.")
			.WithDescription("Atomically updates the recipe without changing its identity. Omitted servings or instructions retain their existing values.")
			.Produces(StatusCodes.Status401Unauthorized);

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
