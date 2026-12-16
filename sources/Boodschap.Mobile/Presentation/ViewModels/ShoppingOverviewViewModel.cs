using System.Windows.Input;
using System.Collections.ObjectModel;
using Boodschap.Features.ShoppingLists.Domain;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class ShoppingOverviewViewModel : ObservableObject
{
	private bool isVisible;
	private bool isActiveEmptyVisible;
	private bool isArchivedHeadingVisible;
	private bool isArchiveExpanded;
	private string archivedHeadingText = string.Empty;
	private readonly string listSummaryFormat;

	public ShoppingOverviewViewModel(
		IStringLocalizer<AppStrings> localizer,
		Func<Task> createListAsync,
		Func<Task> openAssistantAsync,
		Func<ShoppingListCardViewModel?, Task> openListAsync,
		Func<ShoppingListCardViewModel?, Task> saveListAsync,
		Func<ShoppingListCardViewModel?, Task> archiveListAsync,
		Func<ShoppingListCardViewModel?, Task> unarchiveListAsync,
		Func<ShoppingListCardViewModel?, Task> removeArchivedListAsync)
	{
		Eyebrow = localizer["Shopping.HomeEyebrow"].Value;
		Description = localizer["Shopping.HomeDescription"].Value;
		CreateListText = localizer["Shopping.AddNewList"].Value;
		OpenAssistantText = localizer["Assistant.OpenChat"].Value;
		EditText = localizer["Common.Edit"].Value;
		SaveText = localizer["Common.Save"].Value;
		CancelText = localizer["Common.Cancel"].Value;
		ListNamePlaceholder = localizer["Shopping.ListNamePlaceholder"].Value;
		DescriptionPlaceholder = localizer["Shopping.DescriptionPlaceholder"].Value;
		ArchiveText = localizer["Common.Archive"].Value;
		UnarchiveText = localizer["Common.Unarchive"].Value;
		RemoveText = localizer["Shopping.RemoveArchivedList"].Value;
		ArchivedHeading = localizer["Common.Archived"].Value;
		ActiveEmptyText = localizer["Shopping.EmptyState"].Value;
		listSummaryFormat = localizer["Shopping.ListSummary"].Value;

		CreateListCommand = new Command(async () => await createListAsync());
		OpenAssistantCommand = new Command(async () => await openAssistantAsync());
		OpenListCommand = new Command<ShoppingListCardViewModel?>(async list => await openListAsync(list));
		EditListCommand = new Command<ShoppingListCardViewModel?>(BeginListEdit);
		SaveListCommand = new Command<ShoppingListCardViewModel?>(async list => await saveListAsync(list));
		CancelListEditCommand = new Command<ShoppingListCardViewModel?>(list => list?.CancelEdit());
		ArchiveListCommand = new Command<ShoppingListCardViewModel?>(async list => await archiveListAsync(list));
		UnarchiveListCommand = new Command<ShoppingListCardViewModel?>(async list => await unarchiveListAsync(list));
		RemoveArchivedListCommand = new Command<ShoppingListCardViewModel?>(async list => await removeArchivedListAsync(list));
		ToggleArchiveCommand = new Command(() => IsArchiveExpanded = !IsArchiveExpanded);
	}

	public ObservableCollection<ShoppingListCardViewModel> ActiveLists { get; } = [];

	public ObservableCollection<ShoppingListCardViewModel> ArchivedLists { get; } = [];

	public bool IsVisible
	{
		get => isVisible;
		set
		{
			if (SetProperty(ref isVisible, value) && !value)
			{
				CancelListEdits();
			}
		}
	}

	public bool IsActiveEmptyVisible
	{
		get => isActiveEmptyVisible;
		set => SetProperty(ref isActiveEmptyVisible, value);
	}

	public bool IsArchivedHeadingVisible
	{
		get => isArchivedHeadingVisible;
		set => SetProperty(ref isArchivedHeadingVisible, value);
	}

	public bool IsArchiveExpanded
	{
		get => isArchiveExpanded;
		set
		{
			if (SetProperty(ref isArchiveExpanded, value))
			{
				OnPropertyChanged(nameof(ArchiveChevronRotation));
			}
		}
	}

	public double ArchiveChevronRotation => IsArchiveExpanded ? 180 : 0;

	public string ArchivedHeadingText
	{
		get => archivedHeadingText;
		private set => SetProperty(ref archivedHeadingText, value);
	}

	public string Eyebrow { get; }

	public string Description { get; }

	public string CreateListText { get; }
	public string OpenAssistantText { get; }

	public string EditText { get; }

	public string SaveText { get; }

	public string CancelText { get; }

	public string ListNamePlaceholder { get; }

	public string DescriptionPlaceholder { get; }

	public string ArchiveText { get; }

	public string UnarchiveText { get; }

	public string RemoveText { get; }

	public string ArchivedHeading { get; }

	public string ActiveEmptyText { get; }

	public ICommand CreateListCommand { get; }
	public ICommand OpenAssistantCommand { get; }

	public ICommand OpenListCommand { get; }

	public ICommand EditListCommand { get; }

	public ICommand SaveListCommand { get; }

	public ICommand CancelListEditCommand { get; }

	public ICommand ArchiveListCommand { get; }

	public ICommand UnarchiveListCommand { get; }

	public ICommand RemoveArchivedListCommand { get; }

	public ICommand ToggleArchiveCommand { get; }

	public void SetLists(IReadOnlyList<ShoppingList> lists)
	{
		var existingCards = ActiveLists.Concat(ArchivedLists).ToDictionary(card => card.List.Id);
		var cards = lists.Select(list =>
		{
			if (existingCards.TryGetValue(list.Id, out var card))
			{
				card.UpdateList(list);
				return card;
			}

			return new ShoppingListCardViewModel(list, listSummaryFormat);
		}).ToList();
		UpdateCollection(ActiveLists, cards.Where(card => !card.Archived).ToList());
		UpdateCollection(ArchivedLists, cards.Where(card => card.Archived).ToList());

		IsActiveEmptyVisible = ActiveLists.Count == 0;
		IsArchivedHeadingVisible = ArchivedLists.Count > 0;
		ArchivedHeadingText = $"{ArchivedHeading} ({ArchivedLists.Count})";
	}

	private void BeginListEdit(ShoppingListCardViewModel? list)
	{
		if (list is null)
		{
			return;
		}

		CancelListEdits();
		list.BeginEdit();
	}

	private void CancelListEdits()
	{
		foreach (var card in ActiveLists.Concat(ArchivedLists))
		{
			card.CancelEdit();
		}
	}

	private static void UpdateCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> items)
	{
		for (var index = 0; index < items.Count; index++)
		{
			if (index < target.Count && EqualityComparer<T>.Default.Equals(target[index], items[index]))
			{
				continue;
			}

			var existingIndex = target.IndexOf(items[index]);
			if (existingIndex >= 0)
			{
				target.Move(existingIndex, index);
			}
			else
			{
				target.Insert(index, items[index]);
			}
		}

		while (target.Count > items.Count)
		{
			target.RemoveAt(target.Count - 1);
		}
	}
}