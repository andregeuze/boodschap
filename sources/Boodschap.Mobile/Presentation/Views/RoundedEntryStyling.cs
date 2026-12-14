namespace Boodschap.Mobile.Presentation.Views;

internal static class RoundedEntryStyling
{
	public static void Apply(object? sender)
	{
		if (sender is InputView { Handler.PlatformView: global::Android.Widget.EditText input })
		{
			input.BackgroundTintList = global::Android.Content.Res.ColorStateList.ValueOf(global::Android.Graphics.Color.Transparent);
			if (OperatingSystem.IsAndroidVersionAtLeast(29))
			{
				input.TextCursorDrawable?.Mutate()?.SetTint(global::Android.Graphics.Color.White);
			}
		}
	}
}
