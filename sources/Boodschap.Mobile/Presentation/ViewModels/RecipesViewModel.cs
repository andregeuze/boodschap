using System.Net;
using System.Text.Json;
using System.Windows.Input;
using Boodschap.Features.Recipes.Application;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class RecipesViewModel
	: ObservableObject
{
	private readonly NutritionApiClient catalog;
	private readonly IRecipeSearchService recipes;
	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly ILogger<RecipesViewModel> logger;
	private readonly RecipeDraft draft;
	private CancellationToken screenToken;
	private bool isLoading;
	private bool isSearching;
	private string? catalogError;
	private string? searchMessage;
	private RecipeSuggestion? suggestion;

	public RecipesViewModel(NutritionApiClient catalog, IRecipeSearchService recipes,
		IStringLocalizer<AppStrings> localizer, ILogger<RecipesViewModel> logger)
	{
		this.catalog = catalog;
		this.recipes = recipes;
		this.localizer = localizer;
		this.logger = logger;
		draft = new RecipeDraft(Text);

		SelectTemplateCommand = new Command<RecipeTemplate>(template => EditDraft(() => draft.Select(template)));
		NewRecipeCommand = new Command(() => EditDraft(draft.StartNew));
		AddIngredientCommand = new Command(AddIngredient);
		SelectSuggestionCommand = new Command<string>(name => IngredientInput = name);
		ToggleIngredientCommand = new Command<RecipeIngredient>(ingredient =>
		{
			draft.Toggle(ingredient.Id);
			OnPropertyChanged(nameof(Ingredients));
		});
		SearchCommand = new Command(async () => await SearchAsync());
		RetryCatalogCommand = new Command(async () => await LoadCatalogAsync(screenToken));
	}

	public ICommand SelectTemplateCommand { get; }
	public ICommand NewRecipeCommand { get; }
	public ICommand AddIngredientCommand { get; }
	public ICommand SelectSuggestionCommand { get; }
	public ICommand ToggleIngredientCommand { get; }
	public ICommand SearchCommand { get; }
	public ICommand RetryCatalogCommand { get; }

	public string CreateRecipeText => Text("Recipes.CreateRecipe");
	public string IngredientInputLabel => Text("Recipes.IngredientInputLabel");
	public string IngredientPlaceholder => Text("Recipes.IngredientInputPlaceholder");
	public string AddText => Text("Common.Add");
	public string SearchHint => Text("Recipes.SearchHint");
	public string SearchText => Text(isSearching ? "Recipes.SearchWithAiLoading" : "Recipes.SearchWithAi");
	public string EmptyText => Text("Recipes.EmptyDraft");
	public string RetryText => Text("Reconnect.Retry");
	public string SuggestionLabel => Text("Recipes.AiSuggestion");
	public string IngredientsLabel => Text("Recipes.IngredientsTitle");
	public string MethodLabel => Text("Recipes.MethodTitle");
	public string IngredientCountText => localizer["Recipes.IngredientsCount", Suggestion?.Ingredients.Count ?? 0].Value;
	public string Eyebrow => Text(draft.Template.TabLabelKey);
	public string Title => draft.Title;
	public bool IsNewDraft => draft.IsNew;
	public bool IsEditorEnabled => !isLoading && !isSearching;
	public bool CanSearch => IsEditorEnabled && !IsEmpty;
	public bool IsEmpty => draft.Ingredients.Count == 0;
	public bool IsLoading => isLoading;
	public RecipeIngredient[] Ingredients => draft.Ingredients.ToArray();
	public string[] FoodSuggestions => string.IsNullOrWhiteSpace(draft.Input) ? [] : draft.Suggestions.ToArray();
	public RecipeTab[] Tabs => RecipeDraft.Templates
		.Select(template => new RecipeTab(template, Text(template.TabLabelKey), template == draft.Template && !draft.IsNew))
		.ToArray();

	public string IngredientInput
	{
		get => draft.Input;
		set
		{
			draft.Input = value ?? string.Empty;
			OnPropertyChanged();
			OnPropertyChanged(nameof(FoodSuggestions));
		}
	}

	public string? CatalogError
	{
		get => catalogError;
		private set
		{
			if (SetProperty(ref catalogError, value))
			{
				OnPropertyChanged(nameof(HasCatalogError));
			}
		}
	}

	public bool HasCatalogError => CatalogError is not null;

	public string? SearchMessage
	{
		get => searchMessage;
		private set
		{
			if (SetProperty(ref searchMessage, value))
			{
				OnPropertyChanged(nameof(HasSearchMessage));
			}
		}
	}

	public bool HasSearchMessage => SearchMessage is not null;

	public RecipeSuggestion? Suggestion
	{
		get => suggestion;
		private set
		{
			if (SetProperty(ref suggestion, value))
			{
				OnPropertyChanged(nameof(HasSuggestion));
				OnPropertyChanged(nameof(IngredientCountText));
				OnPropertyChanged(nameof(Steps));
			}
		}
	}

	public bool HasSuggestion => Suggestion is not null;
	public string[] Steps => Suggestion?.Steps.Select((step, index) => $"{index + 1}. {step}").ToArray() ?? [];

	public Task OpenAsync(CancellationToken cancellationToken)
	{
		screenToken = cancellationToken;
		isSearching = false;
		isLoading = false;
		draft.SetCatalog([]);
		draft.Select(RecipeDraft.Templates[1]);
		ResetSearch();
		NotifyDraftChanged();
		return LoadCatalogAsync(cancellationToken);
	}

	private async Task LoadCatalogAsync(CancellationToken cancellationToken)
	{
		if (isLoading)
		{
			return;
		}

		isLoading = true;
		CatalogError = null;
		NotifyActivityChanged();
		try
		{
			var foods = await catalog.GetFoodsAsync(cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			draft.SetCatalog(foods.Select(food => food.Name));
			if (!draft.IsNew)
			{
				draft.Select(draft.Template);
			}
			NotifyDraftChanged();
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not load the ingredient catalog.");
			if (!cancellationToken.IsCancellationRequested)
			{
				CatalogError = Text("Recipes.CatalogLoadFailed");
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isLoading = false;
				NotifyActivityChanged();
			}
		}
	}

	private async Task SearchAsync()
	{
		if (!CanSearch)
		{
			return;
		}

		var cancellationToken = screenToken;
		isSearching = true;
		ResetSearch();
		NotifyActivityChanged();
		try
		{
			var results = await recipes.SearchAsync(draft.CreateSearchRequest(), cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			Suggestion = results.FirstOrDefault();
			SearchMessage = Suggestion is null ? Text("Recipes.AiNoSuggestion") : null;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Native recipe search failed.");
			if (!cancellationToken.IsCancellationRequested)
			{
				SearchMessage = Text(exception switch
				{
					HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable } => "Recipes.SearchUnavailable",
					HttpRequestException { StatusCode: HttpStatusCode.GatewayTimeout } or OperationCanceledException => "Recipes.SearchTimedOut",
					_ => "Recipes.SearchFailed"
				});
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isSearching = false;
				NotifyActivityChanged();
			}
		}
	}

	private void EditDraft(Action edit)
	{
		if (IsEditorEnabled)
		{
			edit();
			ResetSearch();
			NotifyDraftChanged();
		}
	}

	private void AddIngredient()
	{
		if (!IsEditorEnabled)
		{
			return;
		}

		if (draft.AddInput())
		{
			ResetSearch();
		}
		NotifyDraftChanged();
	}

	private void ResetSearch()
	{
		SearchMessage = null;
		Suggestion = null;
	}

	private void NotifyDraftChanged()
	{
		OnPropertyChanged(nameof(Tabs));
		OnPropertyChanged(nameof(IsNewDraft));
		OnPropertyChanged(nameof(Eyebrow));
		OnPropertyChanged(nameof(Title));
		OnPropertyChanged(nameof(Ingredients));
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(IngredientInput));
		OnPropertyChanged(nameof(FoodSuggestions));
		OnPropertyChanged(nameof(CanSearch));
	}

	private void NotifyActivityChanged()
	{
		OnPropertyChanged(nameof(IsLoading));
		OnPropertyChanged(nameof(IsEditorEnabled));
		OnPropertyChanged(nameof(CanSearch));
		OnPropertyChanged(nameof(SearchText));
	}

	private string Text(string key) => localizer[key].Value;

	public sealed record RecipeTab(RecipeTemplate Template, string Label, bool IsSelected);
}
