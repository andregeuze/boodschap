using System.Text.Json.Serialization;

namespace Boodschap.Features.Nutrition.Application;

/// <summary>A page of NEVO foods, ordered by name, with the total number of pages.</summary>
public sealed record FoodPageResponse(int Page, IReadOnlyList<FoodSummaryResponse> Items, bool HasNextPage, [property: JsonRequired] int TotalPages)
{
	public const int PageSize = 50;
	public const int MaximumPage = int.MaxValue / PageSize + 1;
}
