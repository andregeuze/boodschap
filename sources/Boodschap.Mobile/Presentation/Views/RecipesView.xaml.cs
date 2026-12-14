namespace Boodschap.Mobile.Presentation.Views;

public partial class RecipesView : ContentView
{
	public RecipesView()
	{
		InitializeComponent();
	}

	private void HandleRecipeEntryHandlerChanged(object? sender, EventArgs e) => RoundedEntryStyling.Apply(sender);

	private void HandleRecipeEntryFocusChanged(object? sender, FocusEventArgs e)
	{
		if (sender is InputView { Parent: Border border })
		{
			border.Stroke = new SolidColorBrush(Color.FromArgb(e.IsFocused ? "#34D399" : "#1AFFFFFF"));
		}
	}
}
