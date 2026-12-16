using System.Windows.Input;
using System.Collections.ObjectModel;
using Boodschap.Features.ShoppingLists.Domain;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class ShoppingListDetailViewModel : ObservableObject
{
	public const double ItemActionRevealWidth = 136;

	private readonly Func<ShoppingItemViewModel?, bool, Task> toggleDoneAsync;
	private readonly Func<ShoppingItemViewModel?, ShoppingItemViewModel?, Task> reorderItemAsync;
	private readonly IStringLocalizer<AppStrings> localizer;
	private bool isVisible;
	private string heading = string.Empty;
	private string description = string.Empty;
	private string summary = string.Empty;
	private bool isEmptyVisible;
	private bool isDoneSectionVisible;
	private bool isDoneSectionExpanded;
	private string doneHeadingText = string.Empty;

	public ShoppingListDetailViewModel(
		IStringLocalizer<AppStrings> localizer,
		Func<Task> goBackAsync,
		Func<Task> editCurrentListAsync,
		Func<Task> archiveCurrentListAsync,
		Func<Task> addItemAsync,
		Func<ShoppingItemViewModel?, bool, Task> toggleDoneAsync,
		Func<ShoppingItemViewModel?, Task> renameItemAsync,
		Func<ShoppingItemViewModel?, Task> removeItemAsync,
		Func<ShoppingItemViewModel?, ShoppingItemViewModel?, Task> reorderItemAsync)
	{
		this.toggleDoneAsync = toggleDoneAsync;
		this.reorderItemAsync = reorderItemAsync;
		this.localizer = localizer;
		BackText = localizer["Common.Back"].Value;
		EditText = localizer["Common.Edit"].Value;
		ArchiveText = localizer["Common.Archive"].Value;
		AddItemText = localizer["Shopping.NewItem"].Value;
		SwipeActionsHint = localizer["Shopping.ItemSwipeActionsHint"].Value;
		EmptyText = localizer["Shopping.EmptyState"].Value;
		RemoveText = localizer["Common.Remove"].Value;
		RenameText = localizer["Common.Edit"].Value;
		DoneHeading = localizer["Shopping.CheckedItems"].Value;

		BackCommand = new Command(async () => await goBackAsync());
		EditCurrentListCommand = new Command(async () => await editCurrentListAsync());
		ArchiveCurrentListCommand = new Command(async () => await archiveCurrentListAsync());
		AddItemCommand = new Command(async () =>
		{
			CloseSwipeActions();
			await addItemAsync();
		});
		RenameItemCommand = new Command<ShoppingItemViewModel?>(async item =>
		{
			CloseSwipeActions();
			await renameItemAsync(item);
		});
		RemoveItemCommand = new Command<ShoppingItemViewModel?>(async item =>
		{
			CloseSwipeActions();
			await removeItemAsync(item);
		});
		ToggleDoneSectionCommand = new Command(() => IsDoneSectionExpanded = !IsDoneSectionExpanded);
	}

	public ObservableCollection<ShoppingItemViewModel> Items { get; } = [];

	public ObservableCollection<ShoppingItemViewModel> OpenItems { get; } = [];

	public ObservableCollection<ShoppingItemViewModel> DoneItems { get; } = [];

	public bool IsDoneSectionVisible
	{
		get => isDoneSectionVisible;
		set
		{
			if (SetProperty(ref isDoneSectionVisible, value))
			{
				OnPropertyChanged(nameof(IsDoneListVisible));
			}
		}
	}

	public bool IsDoneSectionExpanded
	{
		get => isDoneSectionExpanded;
		set
		{
			if (SetProperty(ref isDoneSectionExpanded, value))
			{
				OnPropertyChanged(nameof(DoneChevronRotation));
				OnPropertyChanged(nameof(IsDoneListVisible));
			}
		}
	}

	public bool IsDoneListVisible => IsDoneSectionVisible && IsDoneSectionExpanded;

	public double DoneChevronRotation => IsDoneSectionExpanded ? 180 : 0;

	public string DoneHeadingText
	{
		get => doneHeadingText;
		set => SetProperty(ref doneHeadingText, value);
	}

	public string DoneHeading { get; }

	public ICommand ToggleDoneSectionCommand { get; }

	public bool IsVisible
	{
		get => isVisible;
		set => SetProperty(ref isVisible, value);
	}

	public string Heading
	{
		get => heading;
		set => SetProperty(ref heading, value);
	}

	public string Description
	{
		get => description;
		set => SetProperty(ref description, value);
	}

	public string Summary
	{
		get => summary;
		set => SetProperty(ref summary, value);
	}

	public bool IsEmptyVisible
	{
		get => isEmptyVisible;
		set => SetProperty(ref isEmptyVisible, value);
	}

	public string BackText { get; }

	public string EditText { get; }

	public string ArchiveText { get; }

	public string AddItemText { get; }

	public string SwipeActionsHint { get; }

	public string ReorderInstructions => localizer["Shopping.ReorderInstructions"].Value;

	public string EmptyText { get; }

	public string RemoveText { get; }

	public string RenameText { get; }

	public ICommand BackCommand { get; }

	public ICommand EditCurrentListCommand { get; }

	public ICommand ArchiveCurrentListCommand { get; }

	public ICommand AddItemCommand { get; }

	public ICommand RenameItemCommand { get; }

	public ICommand RemoveItemCommand { get; }

	public Task ToggleDoneAsync(ShoppingItemViewModel? item, bool isDone)
	{
		return toggleDoneAsync(item, isDone);
	}

	public Task ReorderItemAsync(ShoppingItemViewModel? item, ShoppingItemViewModel? targetItem)
	{
		return reorderItemAsync(item, targetItem);
	}

	public void UpdateItemSwipe(ShoppingItemViewModel item, double translationX)
	{
		ArgumentNullException.ThrowIfNull(item);
		CloseSwipeActions(item);
		item.ActionSurfaceTranslationX = Math.Clamp(translationX, -ItemActionRevealWidth, 0);
	}

	public void SetItemSwipeOpen(ShoppingItemViewModel item, bool isOpen)
	{
		ArgumentNullException.ThrowIfNull(item);
		CloseSwipeActions(isOpen ? item : null);
		item.ActionSurfaceTranslationX = isOpen ? -ItemActionRevealWidth : 0;
	}

	public void CloseSwipeActions(ShoppingItemViewModel? except = null)
	{
		foreach (var item in Items)
		{
			if (item != except)
			{
				item.ActionSurfaceTranslationX = 0;
			}
		}
	}

	internal string ReorderMessage(string key, params object[] arguments) => localizer[key, arguments].Value;

	public void SetList(ShoppingList list, IReadOnlyList<ShoppingItemViewModel> items, string summaryText)
	{
		CloseSwipeActions();
		Heading = list.Name;
		Description = list.Description;
		Summary = summaryText;
		ReplaceCollection(Items, items);
		IsEmptyVisible = items.Count == 0;
		RefreshSections();
	}

	public void RefreshSections()
	{
		SyncCollection(OpenItems, [.. Items.Where(item => !item.IsDone)]);
		SyncCollection(DoneItems, [.. Items.Where(item => item.IsDone)]);
		IsDoneSectionVisible = DoneItems.Count > 0;
		DoneHeadingText = $"{DoneHeading} ({DoneItems.Count})";
	}

	public void ClearList()
	{
		CloseSwipeActions();
		Heading = string.Empty;
		Description = string.Empty;
		Summary = string.Empty;
		Items.Clear();
		IsEmptyVisible = false;
		RefreshSections();
	}

	// Moves and inserts in place so unchanged rows keep their rendered views.
	private static void SyncCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> desired)
	{
		for (var index = target.Count - 1; index >= 0; index--)
		{
			if (!desired.Contains(target[index]))
			{
				target.RemoveAt(index);
			}
		}

		for (var index = 0; index < desired.Count; index++)
		{
			var currentIndex = target.IndexOf(desired[index]);
			if (currentIndex < 0)
			{
				target.Insert(index, desired[index]);
			}
			else if (currentIndex != index)
			{
				target.Move(currentIndex, index);
			}
		}
	}

	private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> items)
	{
		target.Clear();
		foreach (var item in items)
		{
			target.Add(item);
		}
	}
}