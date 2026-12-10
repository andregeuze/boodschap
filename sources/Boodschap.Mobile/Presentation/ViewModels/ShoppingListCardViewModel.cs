using System.Globalization;
using Boodschap.Features.ShoppingLists.Domain;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class ShoppingListCardViewModel(ShoppingList list, string summaryFormat) : ObservableObject
{
	private bool isEditing;
	private string editableName = string.Empty;
	private string editableDescription = string.Empty;

	public ShoppingList List { get; private set; } = list;

	public string Name => List.Name;

	public string Description => List.Description;

	public bool IsEditing
	{
		get => isEditing;
		private set
		{
			if (SetProperty(ref isEditing, value))
			{
				OnPropertyChanged(nameof(IsNotEditing));
			}
		}
	}

	public bool IsNotEditing => !IsEditing;

	public string EditableName
	{
		get => editableName;
		set
		{
			if (SetProperty(ref editableName, value))
			{
				OnPropertyChanged(nameof(CanSave));
			}
		}
	}

	public string EditableDescription
	{
		get => editableDescription;
		set => SetProperty(ref editableDescription, value);
	}

	public bool CanSave => !string.IsNullOrWhiteSpace(EditableName);

	public string Summary => string.Format(
		CultureInfo.CurrentCulture,
		summaryFormat,
		List.Items.Count(item => item.IsDone),
		List.Items.Count);

	public bool Archived => List.Archived;

	public void BeginEdit()
	{
		EditableName = Name;
		EditableDescription = Description;
		IsEditing = true;
	}

	public void CancelEdit()
	{
		IsEditing = false;
	}

	public void UpdateList(ShoppingList updatedList)
	{
		List = updatedList;
		OnPropertyChanged(nameof(Name));
		OnPropertyChanged(nameof(Description));
		OnPropertyChanged(nameof(Summary));
		OnPropertyChanged(nameof(Archived));
	}
}