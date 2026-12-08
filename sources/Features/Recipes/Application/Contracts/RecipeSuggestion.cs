namespace Boodschap.Features.Recipes.Application;

/// <summary>A suggested recipe with its ingredients and preparation steps.</summary>
public sealed record RecipeSuggestion
{
	public string Title { get; init; } = string.Empty;
	public string? Why { get; init; }
	public IReadOnlyList<string> Ingredients { get; init; } = [];
	public IReadOnlyList<string> Steps { get; init; } = [];
}