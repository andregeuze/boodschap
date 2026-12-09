using System.Globalization;
using Android.Content;
using Android.Content.PM;
using Boodschap.Features.Updates.Application.Contracts;
using AndroidFileProvider = AndroidX.Core.Content.FileProvider;

namespace Boodschap.Mobile.Presentation.Services;

public sealed class AndroidPackageInstaller
{
	public bool HasInstallPermission()
	{
		if (!OperatingSystem.IsAndroidVersionAtLeast(26))
		{
			return true;
		}

		return GetActivity().PackageManager?.CanRequestPackageInstalls() == true;
	}

	public Task<bool> RequestInstallPermissionAsync() =>
		MainThread.InvokeOnMainThreadAsync(() => GetActivity().RequestInstallPermissionAsync());

	public Task OpenInstallerAsync(string path, AndroidReleaseManifest release) =>
		MainThread.InvokeOnMainThreadAsync(() =>
		{
			var activity = GetActivity();
			var manager = activity.PackageManager ?? throw new InvalidOperationException("Android package manager is unavailable.");
			var package = manager.GetPackageArchiveInfo(path, PackageInfoFlags.MetaData)
				?? throw new InvalidDataException("The downloaded file is not an Android package.");
			var code = OperatingSystem.IsAndroidVersionAtLeast(28) ? package.LongVersionCode : package.VersionCode;
			var app = AppInfo.Current;
			if (package.PackageName != app.PackageName || package.PackageName != release.PackageId ||
				code != release.VersionCode ||
				!long.TryParse(app.BuildString, NumberStyles.None, CultureInfo.InvariantCulture, out var installedCode) ||
				code <= installedCode)
			{
				throw new InvalidDataException("The downloaded APK does not match the newer release for this app.");
			}

			using var file = new Java.IO.File(path);
			var uri = AndroidFileProvider.GetUriForFile(activity, $"{activity.PackageName}.fileProvider", file)
				?? throw new InvalidOperationException("Could not share the downloaded APK with the installer.");
			using var intent = new Intent(Intent.ActionView);
			intent.SetDataAndType(uri, "application/vnd.android.package-archive");
			intent.AddFlags(ActivityFlags.GrantReadUriPermission);
			activity.StartActivity(intent);
		});

	private static MainActivity GetActivity() =>
		Platform.CurrentActivity as MainActivity
			?? throw new InvalidOperationException("A visible Android activity is required to install an update.");
}
