using System.Globalization;
using Boodschap.Features.Recipes.Application;
using Boodschap.Features.Recipes.Presentation.Pages;
using Boodschap.Features.ShoppingLists.Application;
using Boodschap.Features.ShoppingLists.Domain;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.Recipes.Tests;

public sealed class RecipesPageComponentTests
{
	[Fact]
	public void Render_ShowsRecipeEditorWithoutTemporaryNotice()
	{
		using var context = CreateContext();

		var cut = context.Render<RecipesPage>();

		Assert.DoesNotContain("tijdelijk concept", cut.Find("section").TextContent);
		Assert.Contains("Opgeslagen recepten", cut.Find("section").TextContent);
		Assert.True(cut.Find("#recipe-save").HasAttribute("disabled"));
		Assert.NotNull(cut.Find("#recipe-title"));
		Assert.NotNull(cut.Find("input[type=file]"));
		Assert.Contains("Nog geen ingrediënten.", cut.Find("section").TextContent);
		Assert.DoesNotContain("Zoek met AI", cut.Find("section").TextContent);
	}

	[Fact]
	public void Ingredient_CanBeAddedCheckedAndRemoved()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Jachtschotel");
		cut.Find("#recipe-ingredient-input").Input("  2 rode uien  ");
		cut.Find("form").Submit();

		Assert.Equal("Jachtschotel", cut.Find("#recipe-title").GetAttribute("value"));
		Assert.Contains("2 rode uien", cut.Find("li").TextContent);
		cut.Find("input[type=checkbox]").Change(true);
		Assert.Contains("line-through", cut.Find("li span").ClassName);

		cut.Find("button[aria-label='2 rode uien verwijderen']").Click();
		Assert.Empty(cut.FindAll("li"));
		Assert.Contains("Nog geen ingrediënten.", cut.Find("section").TextContent);
	}

	[Fact]
	public void Ingredient_RejectsEmptyAndDuplicateValues()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		cut.Find("form").Submit();
		Assert.Contains("Vul eerst", cut.Find("[role=alert]").TextContent);

		cut.Find("#recipe-ingredient-input").Input("Tomaat");
		cut.Find("form").Submit();
		cut.Find("#recipe-ingredient-input").Input("  tomaat  ");
		cut.Find("form").Submit();

		Assert.Single(cut.FindAll("li"));
		Assert.Contains("staat al", cut.Find("[role=alert]").TextContent);
	}

	[Fact]
	public void SaveAndReopen_UpdatesTheSameRecipeAndItsIngredients()
	{
		var service = new FakeRecipeService();
		using var context = CreateContext(service);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("  Groentesoep  ");
		cut.Find("#recipe-servings").Input("4");
		cut.Find("#recipe-instructions").Input("Snijd de tomaten.\nKook de soep.");
		cut.Find("#recipe-ingredient-input").Input("Tomaat");
		cut.Find("form").Submit();
		cut.Find("input[type=checkbox]").Change(true);
		cut.Find("#recipe-save").Click();
		cut.WaitForAssertion(() => Assert.Contains("Recept opgeslagen.", cut.Find("[role=status]").TextContent));
		Assert.Single(service.Recipes);

		cut.FindAll("button").Single(button => button.TextContent == "Nieuw recept").Click();
		Assert.Equal(string.Empty, cut.Find("#recipe-title").GetAttribute("value"));
		Assert.Equal("1", cut.Find("#recipe-servings").GetAttribute("value"));
		Assert.Equal(string.Empty, cut.Find("#recipe-instructions").GetAttribute("value"));
		cut.Find("button[aria-label='Groentesoep bewerken']").Click();
		cut.WaitForAssertion(() => Assert.Equal("Groentesoep", cut.Find("#recipe-title").GetAttribute("value")));
		Assert.Contains("line-through", cut.Find("li span").ClassName);
		Assert.Equal("4", cut.Find("#recipe-servings").GetAttribute("value"));
		Assert.Equal("Snijd de tomaten.\nKook de soep.", cut.Find("#recipe-instructions").GetAttribute("value"));
		cut.Find("#recipe-title").Input("Tomatensoep");
		cut.Find("#recipe-servings").Input("2");
		cut.Find("#recipe-instructions").Input("Laat de soep koken.");
		Assert.Empty(cut.FindAll("[role=status]"));
		cut.Find("button[aria-label='Tomaat verwijderen']").Click();
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("form").Submit();
		cut.Find("#recipe-save").Click();

		cut.WaitForAssertion(() => Assert.Equal("Tomatensoep", service.Recipes.Single().Title));
		Assert.Equal("Ui", service.Recipes.Single().Ingredients.Single().Name);
		Assert.Equal(2, service.Recipes.Single().Servings);
		Assert.Equal("Laat de soep koken.", service.Recipes.Single().Instructions);
		Assert.Single(service.Recipes);
	}

	[Theory]
	[InlineData("")]
	[InlineData("0")]
	[InlineData("101")]
	[InlineData("abc")]
	public void Save_RejectsInvalidServingsWithoutLosingDraft(string servings)
	{
		var service = new FakeRecipeService();
		using var context = CreateContext(service);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-instructions").Input("Even koken.");
		cut.Find("#recipe-servings").Input(servings);
		cut.Find("#recipe-save").Click();

		Assert.Empty(service.Recipes);
		Assert.Contains("tussen 1 en 100", cut.Find("[role=alert]").TextContent);
		Assert.Equal("Even koken.", cut.Find("#recipe-instructions").GetAttribute("value"));
		cut.Find("#recipe-servings").Input("1");
		Assert.Empty(cut.FindAll("[role=alert]"));
	}

	[Fact]
	public void SaveFailure_PreservesDraftAndShowsDutchError()
	{
		using var context = CreateContext(new FakeRecipeService { FailSave = true });
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Niet kwijt");
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("form").Submit();
		cut.Find("#recipe-save").Click();

		cut.WaitForAssertion(() => Assert.Contains("kon niet worden opgeslagen", cut.Find("[role=alert]").TextContent));
		Assert.Equal("Niet kwijt", cut.Find("#recipe-title").GetAttribute("value"));
		Assert.Contains("Ui", cut.Find("li").TextContent);
	}

	[Fact]
	public void CreateShoppingList_SavesEditsAndTransfersOnlyUncheckedIngredients()
	{
		var recipes = new FakeRecipeService();
		var shopping = new FakeShoppingListService();
		using var context = CreateContext(recipes, shopping);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("form").Submit();
		cut.Find("#recipe-ingredient-input").Input("Tomaat");
		cut.Find("form").Submit();
		cut.Find("#recipe-save").Click();

		cut.Find("#recipe-title").Input("Groentesoep");
		cut.Find("#recipe-instructions").Input("Snijd alles.\nKook.");
		cut.Find("input[type=checkbox]").Change(true);
		cut.Find("#recipe-ingredient-input").Input("Zout");
		cut.Find("#recipe-shopping-list").Click();

		var saved = Assert.Single(recipes.Recipes);
		Assert.Equal("Groentesoep", saved.Title);
		Assert.Equal("Snijd alles.\nKook.", saved.Instructions);
		Assert.Equal(["Ui", "Tomaat", "Zout"], saved.Ingredients.Select(item => item.Name));
		Assert.Equal("Groentesoep", shopping.CreatedName);
		Assert.Equal(["Tomaat", "Zout"], shopping.CreatedItems);
		Assert.EndsWith("/lists/42", context.Services.GetRequiredService<NavigationManager>().Uri);
	}

	[Fact]
	public void CreateShoppingList_WhenAllIngredientsAreChecked_CreatesAnEmptyList()
	{
		var shopping = new FakeShoppingListService();
		using var context = CreateContext(shopping: shopping);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("form").Submit();
		cut.Find("input[type=checkbox]").Change(true);
		cut.Find("#recipe-shopping-list").Click();

		Assert.Empty(shopping.CreatedItems!);
	}

	[Fact]
	public void CreateShoppingList_WhenSaveFails_DoesNotCreateList()
	{
		var shopping = new FakeShoppingListService();
		using var context = CreateContext(new FakeRecipeService { FailSave = true }, shopping);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("#recipe-shopping-list").Click();

		Assert.Equal(0, shopping.CreateCalls);
		Assert.Contains("kon niet worden opgeslagen", cut.Find("[role=alert]").TextContent);
		Assert.Contains("Ui", cut.Find("li").TextContent);
	}

	[Fact]
	public void CreateShoppingList_WhenListCreationFails_RetryUpdatesSameRecipe()
	{
		var recipes = new FakeRecipeService();
		var shopping = new FakeShoppingListService { FailCreation = true };
		using var context = CreateContext(recipes, shopping);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-shopping-list").Click();

		Assert.Contains("Controleer je boodschappenlijsten", cut.Find("[role=alert]").TextContent);
		Assert.Single(recipes.Recipes);
		shopping.FailCreation = false;
		cut.Find("#recipe-shopping-list").Click();
		Assert.Single(recipes.Recipes);
		Assert.Equal(1, recipes.CreateCalls);
		Assert.Equal(2, shopping.CreateCalls);
	}

	[Fact]
	public void CreateShoppingList_WithDuplicatePendingIngredient_ShowsErrorWithoutSaving()
	{
		var recipes = new FakeRecipeService();
		var shopping = new FakeShoppingListService();
		using var context = CreateContext(recipes, shopping);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		cut.Find("#recipe-ingredient-input").Input("Ui");
		cut.Find("form").Submit();
		cut.Find("#recipe-ingredient-input").Input(" ui ");
		cut.Find("#recipe-shopping-list").Click();

		Assert.Contains("staat al", cut.Find("[role=alert]").TextContent);
		Assert.Empty(recipes.Recipes);
		Assert.Equal(0, shopping.CreateCalls);
	}

	[Fact]
	public void Instructions_MirrorUpdatesForMultilineAndLongText()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		var instructions = "Eerste regel\n" + new string('a', 200) + "\n";
		cut.Find("#recipe-instructions").Input(instructions);
		Assert.StartsWith(instructions, cut.Find("[aria-hidden=true].whitespace-pre-wrap").TextContent);
	}

	[Fact]
	public void Save_RejectsWhitespaceOnlyTitle()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("  ");
		Assert.True(cut.Find("#recipe-save").HasAttribute("disabled"));
	}

	[Fact]
	public async Task QueuedSave_DoesNotCreateDuplicateWhileFirstSaveIsPending()
	{
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var service = new FakeRecipeService { SaveGate = gate };
		using var context = CreateContext(service);
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Soep");
		var firstSave = cut.Find("#recipe-save").ClickAsync(new MouseEventArgs());
		cut.WaitForAssertion(() => Assert.Equal(1, service.CreateCalls));
		await cut.Find("#recipe-save").ClickAsync(new MouseEventArgs());
		Assert.Equal(1, service.CreateCalls);
		gate.SetResult();
		await firstSave;
		Assert.Single(service.Recipes);
	}

	private static BunitContext CreateContext(FakeRecipeService? service = null, FakeShoppingListService? shopping = null)
	{
		var culture = CultureInfo.GetCultureInfo("nl-NL");
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;

		var context = new BunitContext();
		context.Services.AddLocalization(options => options.ResourcesPath = "Resources");
		context.Services.AddSingleton<IRecipeService>(service ?? new FakeRecipeService());
		context.Services.AddSingleton<IShoppingListService>(shopping ?? new FakeShoppingListService());
		context.Services.AddSingleton<IRecipeShoppingListService, RecipeShoppingListService>();
		return context;
	}

	private sealed class FakeShoppingListService : IShoppingListService
	{
		public string? CreatedName { get; private set; }
		public IReadOnlyList<string>? CreatedItems { get; private set; }
		public int CreateCalls { get; private set; }
		public bool FailCreation { get; set; }

		public Task<ShoppingList> CreateListWithItemsAsync(string name, string description, IReadOnlyList<string> items, CancellationToken cancellationToken = default)
		{
			CreateCalls++;
			if (FailCreation)
			{
				throw new IOException("Test list creation failure.");
			}
			CreatedName = name;
			CreatedItems = items;
			return Task.FromResult(new ShoppingList { Id = 42, Name = name });
		}

		public Task<IReadOnlyList<ShoppingList>> GetListsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> GetListAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList> CreateListAsync(string name, string description, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> UpdateListDetailsAsync(int listId, string name, string description, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> ArchiveListAsync(int listId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> UnarchiveListAsync(int listId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<bool> RemoveArchivedListAsync(int listId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> AddItemAsync(int listId, string itemName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> RenameItemAsync(int listId, int itemId, string name, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> ToggleDoneAsync(int listId, int itemId, bool isDone, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> RemoveItemAsync(int listId, int itemId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
		public Task<ShoppingList?> ReorderItemAsync(int listId, int itemId, int targetItemId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
	}

	private sealed class FakeRecipeService : IRecipeService
	{
		private readonly Dictionary<int, RecipeResponse> recipes = [];
		public bool FailSave { get; init; }
		public TaskCompletionSource? SaveGate { get; init; }
		public int CreateCalls { get; private set; }
		public IReadOnlyCollection<RecipeResponse> Recipes => recipes.Values;

		public Task<IReadOnlyList<RecipeSummaryResponse>> GetRecipesAsync(CancellationToken cancellationToken = default) =>
			Task.FromResult<IReadOnlyList<RecipeSummaryResponse>>(recipes.Values
				.Select(recipe => new RecipeSummaryResponse(recipe.Id, recipe.Title, recipe.Ingredients.Count)).ToArray());

		public Task<RecipeResponse?> GetRecipeAsync(int id, CancellationToken cancellationToken = default) =>
			Task.FromResult(recipes.GetValueOrDefault(id));

		public async Task<RecipeResponse> CreateRecipeAsync(SaveRecipeRequest request, CancellationToken cancellationToken = default)
		{
			CreateCalls++;
			if (FailSave)
			{
				throw new IOException("Test storage failure.");
			}

			if (SaveGate is not null)
			{
				await SaveGate.Task;
			}

			var recipe = new RecipeResponse(recipes.Count + 1, request.Title.Trim(), request.Ingredients, request.Photo,
				request.Servings ?? 1, request.Instructions ?? string.Empty);
			recipes.Add(recipe.Id, recipe);
			return recipe;
		}

		public Task<RecipeResponse?> UpdateRecipeAsync(int id, SaveRecipeRequest request, CancellationToken cancellationToken = default)
		{
			var recipe = new RecipeResponse(id, request.Title.Trim(), request.Ingredients, request.Photo,
				request.Servings ?? 1, request.Instructions ?? string.Empty);
			recipes[id] = recipe;
			return Task.FromResult<RecipeResponse?>(recipe);
		}
	}
}
