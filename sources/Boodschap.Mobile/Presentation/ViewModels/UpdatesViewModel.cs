using System.Globalization;
using System.Windows.Input;
using Boodschap.Features.Updates.Application.Contracts;
using Boodschap.Features.Updates.Domain;
using Boodschap.Mobile.Presentation.Services;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Graphics;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class UpdatesViewModel : ObservableObject
{
	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly IAndroidUpdateCheckService updateCheckService;
	private readonly IMobileDialogService dialogService;
	private readonly ILogger<UpdatesViewModel> logger;
	private readonly SemaphoreSlim updateLock = new(1, 1);
	private string statusText;
	private string currentVersion = "-";
	private string remoteVersion = "-";
	private Uri? latestApkUrl;
	private Color statusBackgroundColor = Color.FromArgb("#0DFFFFFF");
	private Color statusBorderColor = Color.FromArgb("#1AFFFFFF");
	private Color statusTextColor = Color.FromArgb("#D4D4D4");

	public UpdatesViewModel(
		IStringLocalizer<AppStrings> localizer,
		IAndroidUpdateCheckService updateCheckService,
		IMobileDialogService dialogService,
		ILogger<UpdatesViewModel> logger)
	{
		this.localizer = localizer;
		this.updateCheckService = updateCheckService;
		this.dialogService = dialogService;
		this.logger = logger;
		statusText = localizer["Updates.Checking"].Value;

		Title = localizer["Updates.Title"].Value;
		CurrentVersionLabel = localizer["Updates.CurrentVersion"].Value;
		RemoteVersionLabel = localizer["Updates.RemoteVersion"].Value;
		DownloadUpdateText = localizer["Updates.DownloadApk"].Value;
		CheckAgainText = localizer["Updates.CheckAgain"].Value;

		CheckCommand = new Command(async () => await RefreshAsync());
		OpenLatestVersionCommand = new Command(async () => await OpenLatestVersionAsync());
	}

	public string Title { get; }
	public string CurrentVersionLabel { get; }
	public string RemoteVersionLabel { get; }
	public string DownloadUpdateText { get; }
	public string CheckAgainText { get; }
	public ICommand CheckCommand { get; }
	public ICommand OpenLatestVersionCommand { get; }

	public string StatusText
	{
		get => statusText;
		private set => SetProperty(ref statusText, value);
	}

	public string CurrentVersion
	{
		get => currentVersion;
		private set => SetProperty(ref currentVersion, value);
	}

	public string RemoteVersion
	{
		get => remoteVersion;
		private set => SetProperty(ref remoteVersion, value);
	}

	public bool HasLatestVersionLink => latestApkUrl is not null;

	public Color StatusBackgroundColor
	{
		get => statusBackgroundColor;
		private set => SetProperty(ref statusBackgroundColor, value);
	}

	public Color StatusBorderColor
	{
		get => statusBorderColor;
		private set => SetProperty(ref statusBorderColor, value);
	}

	public Color StatusTextColor
	{
		get => statusTextColor;
		private set => SetProperty(ref statusTextColor, value);
	}

	public async Task RefreshAsync(bool offerUpdate = false)
	{
		await updateLock.WaitAsync();
		try
		{
			StatusText = localizer["Updates.Checking"].Value;
			var app = AppInfo.Current;
			CurrentVersion = $"{app.VersionString} ({app.BuildString})";
			if (!long.TryParse(app.BuildString, NumberStyles.None, CultureInfo.InvariantCulture, out var installedCode))
			{
				logger.LogError("The installed Android version code is invalid: {BuildString}.", app.BuildString);
				SetLatestApkUrl(null);
				ApplyStatus(UpdateAvailability.Unavailable, localizer["Updates.Unavailable"].Value);
				return;
			}

			var result = await updateCheckService.CheckAsync(new AndroidAppVersion(app.PackageName, app.VersionString, installedCode));
			RemoteVersion = result.Release is { } release ? $"{release.VersionName} ({release.VersionCode})" : "-";
			SetLatestApkUrl(result.Availability == UpdateAvailability.UpdateAvailable ? result.Release?.ApkUrl : null);
			ApplyStatus(result.Availability, app.PackageName.EndsWith(".debug", StringComparison.Ordinal)
				? localizer["Updates.DevBuild"].Value
				: result.Availability switch
				{
					UpdateAvailability.UpToDate => localizer["Updates.UpToDate"].Value,
					UpdateAvailability.UpdateAvailable => localizer["Updates.Available"].Value,
					_ => localizer["Updates.Unavailable"].Value
				});

			if (offerUpdate && latestApkUrl is not null && result.Release is { } offeredRelease && await dialogService.ConfirmAsync(
				Title,
				localizer["Updates.OfferApk", offeredRelease.VersionName, app.VersionString],
				DownloadUpdateText,
				localizer["Common.Cancel"]))
			{
				await OpenLatestVersionAsync();
			}
		}
		finally
		{
			updateLock.Release();
		}
	}

	private void SetLatestApkUrl(Uri? url)
	{
		latestApkUrl = url;
		OnPropertyChanged(nameof(HasLatestVersionLink));
	}

	private void ApplyStatus(UpdateAvailability availability, string text)
	{
		StatusText = text;
		(StatusBackgroundColor, StatusBorderColor, StatusTextColor) = availability switch
		{
			UpdateAvailability.UpToDate => (Color.FromArgb("#102A22"), Color.FromArgb("#1E4F42"), Color.FromArgb("#A7F3D0")),
			UpdateAvailability.UpdateAvailable => (Color.FromArgb("#33250A"), Color.FromArgb("#785A16"), Color.FromArgb("#FCD34D")),
			_ => (Color.FromArgb("#0DFFFFFF"), Color.FromArgb("#1AFFFFFF"), Color.FromArgb("#A3A3A3"))
		};
	}

	private async Task OpenLatestVersionAsync()
	{
		if (latestApkUrl is null)
		{
			return;
		}

		try
		{
			if (!await Launcher.Default.OpenAsync(latestApkUrl))
			{
				logger.LogWarning("No browser could open the Android APK download.");
				StatusText = localizer["Updates.DownloadFailed"].Value;
			}
		}
		catch (Exception exception) when (exception is FeatureNotSupportedException or global::Android.Content.ActivityNotFoundException)
		{
			logger.LogWarning(exception, "Opening the Android APK download failed.");
			StatusText = localizer["Updates.DownloadFailed"].Value;
		}
	}
}
