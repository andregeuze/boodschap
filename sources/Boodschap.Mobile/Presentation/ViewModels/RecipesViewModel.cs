using System.Windows.Input;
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
	private RecipeDraft draft = new();
	private RecipePhoto? photo;
	private CancellationToken screenToken;
	private string ingredientInput = string.Empty;
	private string? ingredientError;
	private string? photoError;
	private bool isLoadingPhoto;

	public RecipesViewModel(IStringLocalizer<AppStrings> localizer, ILogger<RecipesViewModel> logger)
	{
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
	}

	public ICommand AddIngredientCommand { get; }
	public ICommand RemoveIngredientCommand { get; }
	public ICommand SelectPhotoCommand { get; }
	public ICommand RemovePhotoCommand { get; }

	public string Heading => Text("Recipes.PageTitle");
	public string TemporaryNotice => Text("Recipes.TemporaryNotice");
	public string TitleLabel => Text("Recipes.TitleLabel");
	public string TitlePlaceholder => Text("Recipes.TitlePlaceholder");
	public string PhotoText => Text(photo is null ? "Recipes.AddPhoto" : "Recipes.ChangePhoto");
	public string RemovePhotoText => Text("Recipes.RemovePhoto");
	public string IngredientsLabel => Text("Recipes.IngredientsTitle");
	public string EmptyText => Text("Recipes.EmptyDraft");
	public string IngredientInputLabel => Text("Recipes.IngredientInputLabel");
	public string IngredientPlaceholder => Text("Recipes.IngredientInputPlaceholder");
	public string AddIngredientText => Text("Recipes.AddIngredient");
	public bool HasPhoto => photo is not null;
	public bool HasNoPhoto => photo is null;
	public bool CanSelectPhoto => !isLoadingPhoto;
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
	public IngredientRow[] Ingredients => draft.Ingredients.Select(ingredient => new IngredientRow(draft, ingredient, localizer)).ToArray();

	public string Title
	{
		get => draft.Title;
		set
		{
			draft.Title = value ?? string.Empty;
			OnPropertyChanged();
		}
	}

	public string IngredientInput
	{
		get => ingredientInput;
		set => SetProperty(ref ingredientInput, value ?? string.Empty);
	}

	public Task OpenAsync(CancellationToken cancellationToken)
	{
		screenToken = cancellationToken;
		draft = new RecipeDraft();
		ingredientInput = string.Empty;
		ingredientError = null;
		photo = null;
		photoError = null;
		isLoadingPhoto = false;
		OnPropertyChanged(nameof(Title));
		OnPropertyChanged(nameof(IngredientInput));
		NotifyIngredientsChanged();
		NotifyPhotoChanged();
		return Task.CompletedTask;
	}

	private void AddIngredient()
	{
		var result = draft.AddIngredient(ingredientInput);
		ingredientError = result switch
		{
			AddIngredientResult.Empty => Text("Recipes.IngredientRequired"),
			AddIngredientResult.Duplicate => Text("Recipes.IngredientDuplicate"),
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
		if (isLoadingPhoto)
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
		NotifyPhotoChanged();
	}

	private void NotifyIngredientsChanged()
	{
		OnPropertyChanged(nameof(Ingredients));
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(IngredientError));
		OnPropertyChanged(nameof(HasIngredientError));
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
	}

	private string Text(string key) => localizer[key].Value;

	public sealed class IngredientRow(RecipeDraft draft, RecipeIngredient ingredient, IStringLocalizer<AppStrings> localizer) : ObservableObject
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
				}
			}
		}
	}
}
