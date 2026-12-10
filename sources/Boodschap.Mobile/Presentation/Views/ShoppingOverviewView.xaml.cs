namespace Boodschap.Mobile.Presentation.Views;

public partial class ShoppingOverviewView : ContentView
{
	public ShoppingOverviewView()
	{
		InitializeComponent();
	}

	private void HandleListEditEntryHandlerChanged(object? sender, EventArgs e)
	{
		if (sender is Entry { Handler.PlatformView: global::Android.Widget.EditText input })
		{
			input.BackgroundTintList = global::Android.Content.Res.ColorStateList.ValueOf(global::Android.Graphics.Color.Transparent);
			if (OperatingSystem.IsAndroidVersionAtLeast(29))
			{
				input.TextCursorDrawable?.Mutate()?.SetTint(global::Android.Graphics.Color.White);
			}
		}
	}
}