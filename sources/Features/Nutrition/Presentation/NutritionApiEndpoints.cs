using Boodschap.Features.Authentication.Application;
using Boodschap.Features.Nutrition.Application;
using Boodschap.Shared.Infrastructure.Authentication;
using CsvHelper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Boodschap.Features.Nutrition.Presentation;

public static class NutritionApiEndpoints
{
	public static void MapNutritionApiEndpoints(this IEndpointRouteBuilder endpoints)
	{
		var group = endpoints.MapGroup("/api/nutrition")
			.WithTags("Nutrition")
			.RequireAuthorization(new AuthorizationPolicyBuilder(ApiAuthenticationDefaults.BearerScheme)
				.RequireAuthenticatedUser()
				.Build());

		group.MapGet("/foods", GetFoodsAsync)
			.WithName("GetNutritionFoods")
			.WithSummary("Lists NEVO foods and their nutrients per 100 grams.")
			.Produces(StatusCodes.Status401Unauthorized);

		group.MapGet("/foods/page", GetFoodPageAsync)
			.WithName("GetNutritionFoodPage")
			.WithSummary("Lists a page of NEVO foods and their nutrients per 100 grams.")
			.Produces(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status400BadRequest);

		group.MapPost("/import", ImportAsync)
			.RequireAuthorization(policy => policy.RequireRole(LocalAuthenticationRoles.Admin))
			.WithMetadata(new RequestSizeLimitAttribute(NevoImportLimits.MaxFileSize))
			.Accepts<Stream>("text/csv")
			.WithName("ImportNutritionFoods")
			.WithSummary("Imports a NEVO details CSV file as an administrator.")
			.Produces(StatusCodes.Status401Unauthorized)
			.Produces(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status413PayloadTooLarge)
			.ProducesProblem(StatusCodes.Status415UnsupportedMediaType);
	}

	private static async Task<Ok<FoodSummaryResponse[]>> GetFoodsAsync(IFoodService foods, CancellationToken cancellationToken)
	{
		var catalog = await foods.GetFoodsAsync(cancellationToken);
		return TypedResults.Ok(catalog.Select(food => new FoodSummaryResponse(
			food.NevoCode, food.Name, food.EnergyKcal, food.Protein, food.Carbohydrates, food.Fat, food.Fiber)).ToArray());
	}

	private static async Task<Results<Ok<FoodPageResponse>, ProblemHttpResult>> GetFoodPageAsync(
		IFoodService foods, CancellationToken cancellationToken, int page = 1)
	{
		if (page < 1 || page > FoodPageResponse.MaximumPage)
		{
			return TypedResults.Problem(title: "Invalid food page.", statusCode: StatusCodes.Status400BadRequest);
		}

		return TypedResults.Ok(await foods.GetFoodPageAsync(page, cancellationToken));
	}

	private static async Task<Results<Ok<FoodImportResult>, ProblemHttpResult>> ImportAsync(
		HttpRequest request,
		IFoodService foods,
		ILogger<NutritionApiLog> logger,
		CancellationToken cancellationToken)
	{
		if (request.ContentLength > NevoImportLimits.MaxFileSize)
		{
			return TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge);
		}

		try
		{
			var result = await foods.ImportNevoDetailsAsync(request.Body, cancellationToken);
			if (result.ImportedFoods == 0)
			{
				logger.LogWarning("The NEVO import request contained no foods.");
				return TypedResults.Problem(title: "The file contained no NEVO foods.", statusCode: StatusCodes.Status400BadRequest);
			}

			return TypedResults.Ok(result);
		}
		catch (CsvHelperException)
		{
			logger.LogWarning("The NEVO import request did not contain a valid details CSV file.");
			return TypedResults.Problem(title: "Invalid NEVO details CSV.", statusCode: StatusCodes.Status400BadRequest);
		}
	}

	private sealed class NutritionApiLog;
}
