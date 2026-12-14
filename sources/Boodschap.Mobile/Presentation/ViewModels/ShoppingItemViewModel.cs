using Boodschap.Features.ShoppingLists.Domain;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class ShoppingItemViewModel(ShoppingListItem item, string reorderFormat) : ObservableObject
{
	private bool isReorderSource;
	private bool isReorderTarget;
	private bool isReorderSelected;

	public ShoppingListItem Item { get; } = item;

	public string Name => Item.Name;

	public string ReorderLabel => string.Format(reorderFormat, Name);

	public bool IsReorderSource
	{
		get => isReorderSource;
		set => SetProperty(ref isReorderSource, value);
	}

	public bool IsReorderTarget
	{
		get => isReorderTarget;
		set => SetProperty(ref isReorderTarget, value);
	}

	public bool IsReorderSelected
	{
		get => isReorderSelected;
		set => SetProperty(ref isReorderSelected, value);
	}

	public bool IsDone => Item.IsDone;

	public void SetIsDone(bool isDone)
	{
		if (Item.IsDone == isDone)
		{
			return;
		}

		Item.IsDone = isDone;
		OnPropertyChanged(nameof(IsDone));
	}
}