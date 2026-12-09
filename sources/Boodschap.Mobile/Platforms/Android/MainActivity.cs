using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using Android.Views;

namespace Boodschap.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
	private const int InstallPermissionRequestCode = 49372;
	private TaskCompletionSource<bool>? installPermissionCompletion;

	protected override void OnCreate(Bundle? savedInstanceState)
	{
		base.OnCreate(savedInstanceState);

#if DEBUG
		Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
#endif

		Window?.SetDecorFitsSystemWindows(true);
		Window?.SetStatusBarColor(Android.Graphics.Color.Rgb(7, 7, 8));
		SetDarkStatusBarIcons();
	}

	protected override void OnResume()
	{
		base.OnResume();
		SetDarkStatusBarIcons();
	}

	internal Task<bool> RequestInstallPermissionAsync()
	{
		if (!OperatingSystem.IsAndroidVersionAtLeast(26))
		{
			return Task.FromResult(true);
		}

		if (installPermissionCompletion is not null)
		{
			throw new InvalidOperationException("An installation permission request is already in progress.");
		}

		var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		installPermissionCompletion = completion;
		try
		{
			using var intent = new Intent(Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse($"package:{PackageName}"));
			StartActivityForResult(intent, InstallPermissionRequestCode);
		}
		catch (Exception exception) when (exception is ActivityNotFoundException or Java.Lang.SecurityException)
		{
			installPermissionCompletion = null;
			throw;
		}

		return completion.Task;
	}

	protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
	{
		base.OnActivityResult(requestCode, resultCode, data);
		if (requestCode == InstallPermissionRequestCode)
		{
			var completion = installPermissionCompletion;
			installPermissionCompletion = null;
			completion?.TrySetResult(OperatingSystem.IsAndroidVersionAtLeast(26) && PackageManager?.CanRequestPackageInstalls() == true);
		}
	}

	protected override void OnDestroy()
	{
		installPermissionCompletion?.TrySetResult(false);
		installPermissionCompletion = null;
		base.OnDestroy();
	}

	private void SetDarkStatusBarIcons()
	{
		if (Window?.DecorView is { } decorView)
		{
#pragma warning disable CS0618
			decorView.SystemUiVisibility = (StatusBarVisibility)((int)decorView.SystemUiVisibility & ~(int)SystemUiFlags.LightStatusBar);
#pragma warning restore CS0618
		}
	}
}
