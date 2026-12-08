using System.Text.Json;
using System.Windows.Input;
using Boodschap.Features.Nutrition.Application;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class NutritionViewModel : ObservableObject
{
	private static readonly FilePickerFileType CsvFiles = new(new Dictionary<DevicePlatform, IEnumerable<string>>
	{
		[DevicePlatform.Android] = ["text/csv", "text/comma-separated-values", "text/plain", "application/vnd.ms-excel"]
	});

	private readonly NutritionApiClient catalog;
	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly ILogger<NutritionViewModel> logger;
	private CancellationToken screenToken;
	private FoodSummaryResponse[] foods = [];
	private int page = 1;
	private int requestedPage = 1;
	private int totalPages;
	private bool isLoading;
	private bool isImporting;
	private bool isAdmin;
	private bool loadFailed;
	private string? status;
	private Color statusColor = Color.FromArgb("#A7F3D0");

	public NutritionViewModel(NutritionApiClient catalog, IStringLocalizer<AppStrings> localizer, ILogger<NutritionViewModel> logger)
	{
		this.catalog = catalog;
		this.localizer = localizer;
		this.logger = logger;
		RetryCommand = new Command(async () => await LoadAsync(requestedPage, screenToken));
		ImportCommand = new Command(async () => await ImportAsync());
		Pagination = new PaginationViewModel(localizer, targetPage => LoadAsync(targetPage, screenToken));
	}

	public ICommand RetryCommand { get; }
	public ICommand ImportCommand { get; }
	public PaginationViewModel Pagination { get; }

	public string Eyebrow => Text("Nutrition.Eyebrow");
	public string Heading => Text("Nutrition.Heading");
	public string Description => Text("Nutrition.Description");
	public string ImportText => Text(isImporting ? "Nutrition.Importing" : "Nutrition.ImportNevoData");
	public string RetryText => Text("Reconnect.Retry");
	public string LoadingText => Text("Nutrition.Loading");
	public string EmptyText => Text("Nutrition.EmptyState");
	public string NevoCode => Text("Nutrition.NevoCode");
	public string FoodName => Text("Nutrition.Food");
	public string Energy => Text("Nutrition.EnergyKcal");
	public string Protein => Text("Nutrition.Protein");
	public string Carbohydrates => Text("Nutrition.Carbohydrates");
	public string Fat => Text("Nutrition.Fat");
	public string Fiber => Text("Nutrition.Fiber");

	public FoodSummaryResponse[] Foods => foods;
	public bool HasFoods => Foods.Length > 0;
	public bool ShowFoods => HasFoods && !isLoading;
	public bool ShowPagination => HasFoods || page > 1;
	public bool IsEmpty => !HasFoods && !isLoading && !loadFailed;
	public bool IsLoading => isLoading;
	public bool CanImport => IsAdmin && !isImporting && !isLoading;
	public bool IsAdmin => isAdmin;
	public bool LoadFailed => loadFailed;
	public string? Status => status;
	public Color StatusColor => statusColor;
	public bool HasStatus => status is not null;

	public Task OpenAsync(bool canImport, CancellationToken cancellationToken)
	{
		screenToken = cancellationToken;
		isAdmin = canImport;
		isLoading = false;
		isImporting = false;
		foods = [];
		page = 1;
		requestedPage = 1;
		totalPages = 0;
		OnPropertyChanged(nameof(IsAdmin));
		SetStatus(null);
		return LoadAsync(1, cancellationToken);
	}

	private async Task LoadAsync(int targetPage, CancellationToken cancellationToken)
	{
		if (isLoading || targetPage < 1 || targetPage > FoodPageResponse.MaximumPage)
		{
			return;
		}

		isLoading = true;
		requestedPage = targetPage;
		loadFailed = false;
		SetStatus(null);
		NotifyStateChanged();
		try
		{
			var result = await catalog.GetFoodPageAsync(targetPage, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			foods = result.Items.ToArray();
			page = result.Page;
			totalPages = result.TotalPages;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not load the nutrition catalog.");
			if (!cancellationToken.IsCancellationRequested)
			{
				loadFailed = true;
				SetStatus(Text("Error.Message"), isError: true);
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isLoading = false;
				NotifyStateChanged();
			}
		}
	}

	private async Task ImportAsync()
	{
		if (!CanImport)
		{
			return;
		}

		var cancellationToken = screenToken;
		isImporting = true;
		NotifyStateChanged();
		try
		{
			var file = await FilePicker.Default.PickAsync(new PickOptions
			{
				PickerTitle = Text("Nutrition.ImportNevoData"),
				FileTypes = CsvFiles
			});
			cancellationToken.ThrowIfCancellationRequested();
			if (file is null)
			{
				return;
			}

			if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
			{
				SetStatus(Text("Nutrition.ImportFailed"), isError: true);
				return;
			}

			var result = await catalog.ImportAsync(file, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
			await LoadAsync(1, cancellationToken);
			if (!cancellationToken.IsCancellationRequested && !loadFailed)
			{
				SetStatus(localizer["Nutrition.ImportSucceeded", result.ImportedFoods].Value);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
			or OperationCanceledException or PermissionException or FeatureNotSupportedException)
		{
			logger.LogWarning(exception, "Could not import the selected NEVO CSV file.");
			if (!cancellationToken.IsCancellationRequested)
			{
				SetStatus(Text("Nutrition.ImportFailed"), isError: true);
			}
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				isImporting = false;
				NotifyStateChanged();
			}
		}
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
		OnPropertyChanged(nameof(Foods));
		OnPropertyChanged(nameof(HasFoods));
		OnPropertyChanged(nameof(ShowFoods));
		OnPropertyChanged(nameof(ShowPagination));
		Pagination.Update(page, totalPages, isLoading || isImporting);
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(IsLoading));
		OnPropertyChanged(nameof(LoadFailed));
		OnPropertyChanged(nameof(CanImport));
		OnPropertyChanged(nameof(ImportText));
	}

	private string Text(string key) => localizer[key].Value;
}
