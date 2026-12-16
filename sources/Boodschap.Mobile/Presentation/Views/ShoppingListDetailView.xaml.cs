using Boodschap.Mobile.Presentation.ViewModels;

namespace Boodschap.Mobile.Presentation.Views;

public partial class ShoppingListDetailView : ContentView
{
	public ShoppingListDetailView()
	{
		InitializeComponent();
	}

	private async void HandleItemCheckedChanged(object? sender, CheckedChangedEventArgs e)
	{
		if (BindingContext is not ShoppingListDetailViewModel viewModel ||
			(sender as BindableObject)?.BindingContext is not ShoppingItemViewModel item ||
			item.IsDone == e.Value)
		{
			return;
		}

		viewModel.CloseSwipeActions();
		await viewModel.ToggleDoneAsync(item, e.Value);
	}
}