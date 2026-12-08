namespace Boodschap.Features.Nutrition.Application;

/// <summary>NEVO food identity and nutrient values per 100 grams.</summary>
public sealed record FoodSummaryResponse(
	string NevoCode,
	string Name,
	decimal EnergyKcal,
	decimal Protein,
	decimal Carbohydrates,
	decimal Fat,
	decimal Fiber);
