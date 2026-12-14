namespace Boodschap.Features.Recipes.Domain;

public sealed class Recipe
{
	public int Id { get; set; }
	public string Title { get; set; } = string.Empty;
	public int Servings { get; set; } = 1;
	public string Instructions { get; set; } = string.Empty;
	public string? PhotoContentType { get; set; }
	public byte[]? PhotoBytes { get; set; }
	public List<Ingredient> Ingredients { get; set; } = [];
}

public sealed class Ingredient
{
	public int Id { get; set; }
	public int RecipeId { get; set; }
	public string Name { get; set; } = string.Empty;
	public bool IsChecked { get; set; }
	public int Position { get; set; }
}
