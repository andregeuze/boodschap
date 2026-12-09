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
	private readonly IAndroidApkDownloader downloader;
	private readonly AndroidPackageInstaller installer;
	private readonly IMobileDialogService dialogService;
	private readonly ILogger<UpdatesViewModel> logger;
	private readonly SemaphoreSlim updateLock = new(1, 1);
	private string statusText;
	private string currentVersion = "-";
	private string remoteVersion = "-";
	private AndroidReleaseManifest? latestRelease;
	private bool isChecking;
	private bool isInstalling;
	private Color statusBackgroundColor = Color.FromArgb("#0DFFFFFF");
	private Color statusBorderColor = Color.FromArgb("#1AFFFFFF");
	private Color statusTextColor = Color.FromArgb("#D4D4D4");

	public UpdatesViewModel(
		IStringLocalizer<AppStrings> localizer,
		IAndroidUpdateCheckService updateCheckService,
		IAndroidApkDownloader downloader,
		AndroidPackageInstaller installer,
		IMobileDialogService dialogService,
		ILogger<UpdatesViewModel> logger)
	{
		this.localizer = localizer;
		this.updateCheckService = updateCheckService;
		this.downloader = downloader;
		this.installer = installer;
		this.dialogService = dialogService;
		this.logger = logger;
		statusText = localizer["Updates.Checking"].Value;

		Title = localizer["Updates.Title"].Value;
		CurrentVersionLabel = localizer["Updates.CurrentVersion"].Value;
		RemoteVersionLabel = localizer["Updates.RemoteVersion"].Value;
		DownloadUpdateText = localizer["Updates.DownloadApk"].Value;
		CheckAgainText = localizer["Updates.CheckAgain"].Value;

		CheckCommand = new Command(async () => await RefreshAsync());
		InstallUpdateCommand = new Command(async () => await InstallLatestVersionAsync());
	}

	public string Title { get; }
	public string CurrentVersionLabel { get; }
	public string RemoteVersionLabel { get; }
	public string DownloadUpdateText { get; }
	public string CheckAgainText { get; }
	public ICommand CheckCommand { get; }
	public ICommand InstallUpdateCommand { get; }
	public bool HasLatestVersionLink => latestRelease is not null;
	public bool CanInteract => !isChecking && !isInstalling;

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
		AndroidReleaseManifest? offeredRelease = null;
		await updateLock.WaitAsync();
		try
		{
			if (isInstalling)
			{
				return;
			}

			isChecking = true;
			OnPropertyChanged(nameof(CanInteract));
			StatusText = localizer["Updates.Checking"].Value;
			var app = AppInfo.Current;
			CurrentVersion = $"{app.VersionString} ({app.BuildString})";
			if (!long.TryParse(app.BuildString, NumberStyles.None, CultureInfo.InvariantCulture, out var installedCode))
			{
				logger.LogError("The installed Android version code is invalid: {BuildString}.", app.BuildString);
				RemoteVersion = "-";
				SetLatestRelease(null);
				ApplyStatus(UpdateAvailability.Unavailable, localizer["Updates.Unavailable"].Value);
				return;
			}

			var result = await updateCheckService.CheckAsync(new AndroidAppVersion(app.PackageName, app.VersionString, installedCode));
			RemoteVersion = result.Release is { } release ? $"{release.VersionName} ({release.VersionCode})" : "-";
			SetLatestRelease(result.Availability == UpdateAvailability.UpdateAvailable ? result.Release : null);
			ApplyStatus(result.Availability, app.PackageName.EndsWith(".debug", StringComparison.Ordinal)
				? localizer["Updates.DevBuild"].Value
				: result.Availability switch
				{
					UpdateAvailability.UpToDate => localizer["Updates.UpToDate"].Value,
					UpdateAvailability.UpdateAvailable => localizer["Updates.Available"].Value,
					_ => localizer["Updates.Unavailable"].Value
				});
			offeredRelease = offerUpdate ? latestRelease : null;
		}
		finally
		{
			isChecking = false;
			OnPropertyChanged(nameof(CanInteract));
			updateLock.Release();
		}

		if (offeredRelease is not null && await dialogService.ConfirmAsync(
			Title,
			localizer["Updates.OfferApk", offeredRelease.VersionName, AppInfo.Current.VersionString],
			DownloadUpdateText,
			localizer["Common.Cancel"]))
		{
			await InstallLatestVersionAsync();
		}
	}

	private void SetLatestRelease(AndroidReleaseManifest? release)
	{
		latestRelease = release;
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

	private async Task InstallLatestVersionAsync()
	{
		AndroidReleaseManifest? release;
		await updateLock.WaitAsync();
		try
		{
			release = latestRelease;
			if (release is null || isInstalling)
			{
				return;
			}

			isInstalling = true;
			OnPropertyChanged(nameof(CanInteract));
		}
		finally
		{
			updateLock.Release();
		}

		var failureKey = "Updates.PermissionSettingsFailed";
		try
		{
			if (!installer.HasInstallPermission())
			{
				if (!await dialogService.ConfirmAsync(
					Title,
					localizer["Updates.InstallPermissionExplanation"],
					localizer["Updates.OpenSettings"],
					localizer["Common.Cancel"]) ||
					!await installer.RequestInstallPermissionAsync())
				{
					ApplyStatus(UpdateAvailability.Unavailable, localizer["Updates.InstallPermissionDenied"].Value);
					return;
				}
			}

			StatusText = localizer["Updates.Downloading"].Value;
			failureKey = "Updates.DownloadFailed";
			var path = await downloader.DownloadAsync(release, Path.Combine(FileSystem.CacheDirectory, "updates"));
			failureKey = "Updates.InstallFailed";
			await installer.OpenInstallerAsync(path, release);
			ApplyStatus(UpdateAvailability.UpdateAvailable, localizer["Updates.ConfirmInstallation"].Value);
		}
		catch (InvalidDataException exception)
		{
			logger.LogWarning(exception, "The downloaded Android update could not be verified.");
			ApplyStatus(UpdateAvailability.Unavailable, localizer["Updates.VerificationFailed"].Value);
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException
			or OperationCanceledException or InvalidOperationException or global::Android.Content.ActivityNotFoundException
			or Java.Lang.SecurityException)
		{
			logger.LogWarning(exception, "Downloading or opening the Android update failed.");
			ApplyStatus(UpdateAvailability.Unavailable, localizer[failureKey].Value);
		}
		finally
		{
			isInstalling = false;
			OnPropertyChanged(nameof(CanInteract));
		}
	}
}
