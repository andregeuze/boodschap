namespace Boodschap.Mobile.Presentation.Views;

public partial class ShoppingOverviewView : ContentView
{
	public ShoppingOverviewView()
	{
		InitializeComponent();
	}

	private void HandleListEditEntryHandlerChanged(object? sender, EventArgs e) => RoundedEntryStyling.Apply(sender);
}