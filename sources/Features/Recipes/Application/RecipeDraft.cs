namespace Boodschap.Features.Recipes.Application;

public sealed class RecipeDraft(Func<string, string> translate)
{
	public static IReadOnlyList<RecipeTemplate> Templates { get; } =
	[
		new("Recipes.Tab.Favorites", "Recipes.Sample.TrayBake.Title", null,
			["Zalm", "Aardappels", "Broccoli", "Citroen", "Dille"]),
		new("Recipes.Tab.Dinner", "Recipes.Sample.CreamyCoconutChicken.Title", "dinner",
			["Mozzarella", "Kokosroom", "Penne", "Kipfilet", "Courgette"]),
		new("Recipes.Tab.Lunch", "Recipes.Sample.QuickNoodleBowl.Title", "lunch",
			["Noedels", "Paksoi", "Ei", "Bosui", "Chiliolie"])
	];

	private readonly List<RecipeIngredient> ingredients = [];
	private IReadOnlyList<string> knownNames = [];

	public RecipeTemplate Template { get; private set; } = Templates[1];
	public IReadOnlyList<RecipeIngredient> Ingredients => ingredients;
	public string Input { get; set; } = string.Empty;
	public bool IsNew { get; private set; }
	public string Title => translate(IsNew ? "Recipes.CreateRecipe" : Template.TitleKey);
	public IEnumerable<string> Suggestions => knownNames
		.Where(name => string.IsNullOrWhiteSpace(Input) || name.Contains(Input, StringComparison.CurrentCultureIgnoreCase))
		.Distinct(StringComparer.CurrentCultureIgnoreCase)
		.Take(8);

	public void SetCatalog(IEnumerable<string> names)
	{
		knownNames = names.Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
	}

	public void Select(RecipeTemplate template)
	{
		Template = template;
		IsNew = false;
		Input = string.Empty;
		ingredients.Clear();
		foreach (var name in template.Ingredients)
		{
			Add(ResolveFoodLabel(translate($"Recipes.Ingredient.{name}")));
		}
	}

	public void StartNew()
	{
		IsNew = true;
		Input = string.Empty;
		ingredients.Clear();
	}

	public bool AddInput()
	{
		var input = Input.Trim();
		Input = string.Empty;
		if (input.Length == 0)
		{
			return false;
		}
		var name = ResolveFoodLabel(input);
		if (ingredients.Any(ingredient => string.Equals(ingredient.Name, name, StringComparison.CurrentCultureIgnoreCase)))
		{
			return false;
		}

		IsNew = true;
		Add(name);
		return true;
	}

	public void Toggle(int id)
	{
		var index = ingredients.FindIndex(ingredient => ingredient.Id == id);
		if (index >= 0)
		{
			ingredients[index] = ingredients[index] with { IsChecked = !ingredients[index].IsChecked };
		}
	}

	public RecipeSearchRequest CreateSearchRequest() =>
		new(ingredients.Select(ingredient => ingredient.Name).ToArray(), Template.MealType);

	private void Add(string name) => ingredients.Add(new RecipeIngredient(ingredients.Count + 1, name));

	private string ResolveFoodLabel(string name) => knownNames.FirstOrDefault(candidate =>
		candidate.Contains(name, StringComparison.CurrentCultureIgnoreCase)
		|| name.Contains(candidate, StringComparison.CurrentCultureIgnoreCase)) ?? name;
}

public sealed record RecipeTemplate(string TabLabelKey, string TitleKey, string? MealType, IReadOnlyList<string> Ingredients);

public sealed record RecipeIngredient(int Id, string Name, bool IsChecked = false);
