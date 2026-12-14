using System.Windows.Input;
using System.Text.Json;
using Boodschap.Features.Recipes.Application;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class RecipesViewModel : ObservableObject
{
	private static readonly FilePickerFileType PhotoFiles = new(new Dictionary<DevicePlatform, IEnumerable<string>>
	{
		[DevicePlatform.Android] = ["image/jpeg", "image/png", "image/webp"]
	});

	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly ILogger<RecipesViewModel> logger;
	private readonly IRecipeService recipes;
	private readonly IRecipeShoppingListService recipeShoppingLists;
	private RecipeDraft draft = new();
	private RecipePhoto? photo;
	private CancellationToken screenToken;
	private string ingredientInput = string.Empty;
	private string? ingredientError;
	private string? servingsError;
	private string? photoError;
	private bool isLoadingPhoto;
	private bool isBusy;
	private bool loadFailed;
	private RecipeSummaryResponse[] savedRecipes = [];
	private string? status;
	private Color statusColor = Color.FromArgb("#A7F3D0");

	public RecipesViewModel(IRecipeService recipes, IRecipeShoppingListService recipeShoppingLists, IStringLocalizer<AppStrings> localizer, ILogger<RecipesViewModel> logger)
	{
		this.recipes = recipes;
		this.recipeShoppingLists = recipeShoppingLists;
		this.localizer = localizer;
		this.logger = logger;
		AddIngredientCommand = new Command(AddIngredient);
		RemoveIngredientCommand = new Command<IngredientRow>(row =>
		{
			draft.RemoveIngredient(row.Id);
			NotifyIngredientsChanged();
		});
		SelectPhotoCommand = new Command(async () => await SelectPhotoAsync());
		RemovePhotoCommand = new Command(RemovePhoto);
		SaveCommand = new Command(async () => await SaveAsync(), () => CanSave);
		CreateShoppingListCommand = new Command(async () => await SaveAsync(createShoppingList: true), () => CanSave);
		NewRecipeCommand = new Command(ResetDraft, () => CanEdit);
		OpenRecipeCommand = new Command<RecipeSummaryResponse>(async recipe => await OpenRecipeAsync(recipe.Id), _ => CanEdit);
		RetryCommand = new Command(async () => await LoadRecipesAsync(), () => CanEdit);
	}

	public ICommand AddIngredientCommand { get; }
	public ICommand RemoveIngredientCommand { get; }
	public ICommand SelectPhotoCommand { get; }
	public ICommand RemovePhotoCommand { get; }
	public ICommand SaveCommand { get; }
	public ICommand CreateShoppingListCommand { get; }
	public ICommand NewRecipeCommand { get; }
	public ICommand OpenRecipeCommand { get; }
	public ICommand RetryCommand { get; }

	public string Heading => Text("Recipes.PageTitle");
	public string SaveText => Text("Common.Save");
	public string CreateShoppingListText => Text("Recipes.CreateShoppingList");
	public string NewRecipeText => Text("Recipes.CreateRecipe");
	public string SavedRecipesText => Text("Recipes.SavedRecipes");
	public string NoSavedRecipesText => Text("Recipes.NoSavedRecipes");
	public string LoadingText => Text("Recipes.Loading");
	public string RetryText => Text("Reconnect.Retry");
	public SavedRecipeRow[] SavedRecipes => savedRecipes.Select(recipe => new SavedRecipeRow(
		recipe, localizer["Recipes.SavedIngredientCount", recipe.IngredientCount].Value,
		localizer["Recipes.EditRecipe", recipe.Title].Value)).ToArray();
	public bool HasNoSavedRecipes => savedRecipes.Length == 0 && !isBusy && !loadFailed;
	public bool IsBusy => isBusy;
	public bool CanEdit => !isBusy && !isLoadingPhoto;
	public bool CanSave => CanEdit && !string.IsNullOrWhiteSpace(draft.Title);
	public bool LoadFailed => loadFailed;
	public string? Status => status;
	public bool HasStatus => status is not null;
	public Color StatusColor => statusColor;
	public string TitleLabel => Text("Recipes.TitleLabel");
	public string TitlePlaceholder => Text("Recipes.TitlePlaceholder");
	public string PhotoText => Text(photo is null ? "Recipes.AddPhoto" : "Recipes.ChangePhoto");
	public string RemovePhotoText => Text("Recipes.RemovePhoto");
	public string IngredientsLabel => Text("Recipes.IngredientsTitle");
	public string ServingsLabel => Text("Recipes.ServingsLabel");
	public string InstructionsLabel => Text("Recipes.MethodTitle");
	public string InstructionsPlaceholder => Text("Recipes.InstructionsPlaceholder");
	public string? ServingsError => servingsError;
	public bool HasServingsError => servingsError is not null;
	public string EmptyText => Text("Recipes.EmptyDraft");
	public string IngredientInputLabel => Text("Recipes.IngredientInputLabel");
	public string IngredientPlaceholder => Text("Recipes.IngredientInputPlaceholder");
	public string AddIngredientText => Text("Recipes.AddIngredient");
	public bool HasPhoto => photo is not null;
	public bool HasNoPhoto => photo is null;
	public bool CanSelectPhoto => CanEdit;
	public bool IsEmpty => draft.Ingredients.Count == 0;
	public bool HasIngredientError => ingredientError is not null;
	public bool HasPhotoError => photoError is not null;
	public string? IngredientError => ingredientError;
	public string? PhotoError => photoError;
	public ImageSource? PhotoSource
	{
		get
		{
			var selectedPhoto = photo;
			return selectedPhoto is null ? null : ImageSource.FromStream(() => new MemoryStream(selectedPhoto.Bytes, writable: false));
		}
	}
	public IngredientRow[] Ingredients => draft.Ingredients.Select(ingredient =>
		new IngredientRow(draft, ingredient, localizer, () => SetStatus(null))).ToArray();

	public event Func<int, Task>? ShoppingListCreated;

	public string Title
	{
		get => draft.Title;
		set
		{
			if (draft.Title == value)
			{
				return;
			}

			draft.Title = value ?? string.Empty;
			OnPropertyChanged();
			SetStatus(null);
			NotifyStateChanged();
		}
	}

	public string IngredientInput
	{
		get => ingredientInput;
		set => SetProperty(ref ingredientInput, value ?? string.Empty);
	}

	public string ServingsInput
	{
		get => draft.ServingsInput;
		set
		{
			var newValue = value ?? string.Empty;
			if (draft.ServingsInput == newValue)
			{
				return;
			}

			draft.ServingsInput = newValue;
			servingsError = null;
			OnPropertyChanged();
			OnPropertyChanged(nameof(ServingsError));
			OnPropertyChanged(nameof(HasServingsError));
			SetStatus(null);
		}
	}

	public string Instructions
	{
		get => draft.Instructions;
		set
		{
			var newValue = value ?? string.Empty;
			if (draft.Instructions == newValue)
			{
				return;
			}

			draft.Instructions = newValue;
			OnPropertyChanged();
			SetStatus(null);
		}
	}

	public Task OpenAsync(CancellationToken cancellationToken)
	{
		screenToken = cancellationToken;
		isBusy = false;
		savedRecipes = [];
		loadFailed = false;
		ResetDraft();
		return LoadRecipesAsync();
	}

	private void ResetDraft()
	{
		draft = new RecipeDraft();
		ingredientInput = string.Empty;
		ingredientError = null;
		servingsError = null;
		photo = null;
		photoError = null;
		isLoadingPhoto = false;
		OnPropertyChanged(nameof(Title));
		NotifyRecipeDetailsChanged();
		OnPropertyChanged(nameof(IngredientInput));
		NotifyIngredientsChanged();
		NotifyPhotoChanged();
		SetStatus(null);
		NotifyStateChanged();
	}

	private async Task LoadRecipesAsync()
	{
		if (isBusy)
		{
			return;
		}

		var cancellationToken = screenToken;
		isBusy = true;
		loadFailed = false;
		NotifyStateChanged();
		try
		{
			var result = await recipes.GetRecipesAsync(cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			savedRecipes = result.ToArray();
			SetStatus(null);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not load saved recipes.");
			if (!cancellationToken.IsCancellationRequested)
			{
				loadFailed = true;
				SetStatus(Text("Recipes.LoadFailed"), isError: true);
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isBusy = false;
				NotifyStateChanged();
			}
		}
	}

	private async Task OpenRecipeAsync(int id)
	{
		if (!CanEdit)
		{
			return;
		}

		var cancellationToken = screenToken;
		isBusy = true;
		SetStatus(null);
		NotifyStateChanged();
		try
		{
			var recipe = await recipes.GetRecipeAsync(id, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			if (recipe is null)
			{
				SetStatus(Text("Recipes.NotFound"), isError: true);
				return;
			}

			draft.Load(recipe);
			photo = recipe.Photo;
			ingredientInput = string.Empty;
			ingredientError = photoError = servingsError = null;
			OnPropertyChanged(nameof(Title));
			NotifyRecipeDetailsChanged();
			OnPropertyChanged(nameof(IngredientInput));
			NotifyIngredientsChanged();
			NotifyPhotoChanged();
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not open recipe {RecipeId}.", id);
			if (!cancellationToken.IsCancellationRequested)
			{
				SetStatus(Text("Recipes.LoadFailed"), isError: true);
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isBusy = false;
				NotifyStateChanged();
			}
		}
	}

	private async Task SaveAsync(bool createShoppingList = false)
	{
		if (!CanEdit)
		{
			return;
		}

		if (createShoppingList && !string.IsNullOrWhiteSpace(ingredientInput))
		{
			AddIngredient();
			if (ingredientError is not null)
			{
				return;
			}
		}

		var request = draft.CreateSaveRequest(photo);
		var errors = request.GetValidationErrors();
		if (errors.ContainsKey(nameof(SaveRecipeRequest.Servings)))
		{
			servingsError = Text("Recipes.InvalidServings");
			NotifyRecipeDetailsChanged();
			return;
		}

		if (errors.Count > 0)
		{
			SetStatus(Text("Recipes.InvalidRecipe"), isError: true);
			return;
		}

		var cancellationToken = screenToken;
		isBusy = true;
		SetStatus(null);
		NotifyStateChanged();
		var errorKey = "Recipes.SaveFailed";
		try
		{
			var saved = draft.Id is { } id
				? await recipes.UpdateRecipeAsync(id, request, cancellationToken)
				: await recipes.CreateRecipeAsync(request, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			if (saved is null)
			{
				SetStatus(Text("Recipes.NotFound"), isError: true);
				return;
			}

			draft.Load(saved);
			OnPropertyChanged(nameof(Title));
			NotifyRecipeDetailsChanged();
			NotifyIngredientsChanged();
			savedRecipes = savedRecipes.Where(recipe => recipe.Id != saved.Id)
				.Append(new RecipeSummaryResponse(saved.Id, saved.Title, saved.Ingredients.Count))
				.OrderBy(recipe => recipe.Title).ThenBy(recipe => recipe.Id).ToArray();
			if (createShoppingList)
			{
				errorKey = "Recipes.ShoppingListFailed";
				var listId = await recipeShoppingLists.CreateAsync(saved, cancellationToken);
				cancellationToken.ThrowIfCancellationRequested();
				SetStatus(Text("Recipes.ShoppingListCreated"));
				if (ShoppingListCreated is { } navigate)
				{
					await navigate(listId);
				}
			}
			else
			{
				SetStatus(Text("Recipes.Saved"));
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not complete the recipe operation.");
			if (!cancellationToken.IsCancellationRequested)
			{
				SetStatus(Text(errorKey), isError: true);
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isBusy = false;
				NotifyStateChanged();
			}
		}
	}

	private void AddIngredient()
	{
		SetStatus(null);
		var result = draft.AddIngredient(ingredientInput);
		ingredientError = result switch
		{
			AddIngredientResult.Empty => Text("Recipes.IngredientRequired"),
			AddIngredientResult.Duplicate => Text("Recipes.IngredientDuplicate"),
			AddIngredientResult.TooLong => Text("Recipes.IngredientTooLong"),
			_ => null
		};
		if (result == AddIngredientResult.Added)
		{
			IngredientInput = string.Empty;
		}

		NotifyIngredientsChanged();
	}

	private async Task SelectPhotoAsync()
	{
		if (!CanEdit)
		{
			return;
		}

		var cancellationToken = screenToken;
		isLoadingPhoto = true;
		photoError = null;
		NotifyPhotoChanged();
		try
		{
			var file = await FilePicker.Default.PickAsync(new PickOptions
			{
				PickerTitle = PhotoText,
				FileTypes = PhotoFiles
			});
			cancellationToken.ThrowIfCancellationRequested();
			if (file is null)
			{
				return;
			}

			var contentType = file.ContentType;
			if (string.IsNullOrEmpty(contentType) || contentType == "application/octet-stream")
			{
				contentType = Path.GetExtension(file.FileName).ToLowerInvariant() switch
				{
					".jpg" or ".jpeg" => "image/jpeg",
					".png" => "image/png",
					".webp" => "image/webp",
					_ => contentType
				};
			}

			await using var stream = await file.OpenReadAsync();
			var selectedPhoto = await RecipePhoto.ReadAsync(stream, contentType, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			photo = selectedPhoto;
			SetStatus(null);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (InvalidDataException)
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				photoError = Text("Recipes.InvalidPhoto");
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PermissionException or FeatureNotSupportedException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not read recipe photo.");
			if (!cancellationToken.IsCancellationRequested)
			{
				photoError = Text("Recipes.PhotoReadFailed");
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isLoadingPhoto = false;
				NotifyPhotoChanged();
			}
		}
	}

	private void RemovePhoto()
	{
		photo = null;
		photoError = null;
		SetStatus(null);
		NotifyPhotoChanged();
	}

	private void NotifyIngredientsChanged()
	{
		SetStatus(null);
		OnPropertyChanged(nameof(Ingredients));
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(IngredientError));
		OnPropertyChanged(nameof(HasIngredientError));
	}

	private void NotifyRecipeDetailsChanged()
	{
		OnPropertyChanged(nameof(ServingsInput));
		OnPropertyChanged(nameof(Instructions));
		OnPropertyChanged(nameof(ServingsError));
		OnPropertyChanged(nameof(HasServingsError));
	}

	private void NotifyPhotoChanged()
	{
		OnPropertyChanged(nameof(PhotoSource));
		OnPropertyChanged(nameof(PhotoText));
		OnPropertyChanged(nameof(HasPhoto));
		OnPropertyChanged(nameof(HasNoPhoto));
		OnPropertyChanged(nameof(CanSelectPhoto));
		OnPropertyChanged(nameof(PhotoError));
		OnPropertyChanged(nameof(HasPhotoError));
		NotifyStateChanged();
	}

	private void SetStatus(string? message, bool isError = false)
	{
		status = message;
		statusColor = Color.FromArgb(isError ? "#FDA4AF" : "#A7F3D0");
		OnPropertyChanged(nameof(Status));
		OnPropertyChanged(nameof(HasStatus));
		OnPropertyChanged(nameof(StatusColor));
	}

	private void NotifyStateChanged()
	{
		OnPropertyChanged(nameof(SavedRecipes));
		OnPropertyChanged(nameof(HasNoSavedRecipes));
		OnPropertyChanged(nameof(IsBusy));
		OnPropertyChanged(nameof(CanEdit));
		OnPropertyChanged(nameof(CanSave));
		OnPropertyChanged(nameof(CanSelectPhoto));
		OnPropertyChanged(nameof(LoadFailed));
		((Command)SaveCommand).ChangeCanExecute();
		((Command)CreateShoppingListCommand).ChangeCanExecute();
		((Command)NewRecipeCommand).ChangeCanExecute();
		((Command)OpenRecipeCommand).ChangeCanExecute();
		((Command)RetryCommand).ChangeCanExecute();
	}

	private string Text(string key) => localizer[key].Value;

	public sealed record SavedRecipeRow(RecipeSummaryResponse Recipe, string IngredientCountText, string EditLabel);

	public sealed class IngredientRow(RecipeDraft draft, RecipeIngredient ingredient, IStringLocalizer<AppStrings> localizer, Action changed) : ObservableObject
	{
		private bool isChecked = ingredient.IsChecked;

		public int Id => ingredient.Id;
		public string Name => ingredient.Name;
		public string CheckLabel => localizer["Recipes.CheckIngredient", Name].Value;
		public string RemoveLabel => localizer["Recipes.RemoveIngredient", Name].Value;

		public bool IsChecked
		{
			get => isChecked;
			set
			{
				if (SetProperty(ref isChecked, value))
				{
					draft.ToggleIngredient(Id);
					changed();
				}
			}
		}
	}
}
