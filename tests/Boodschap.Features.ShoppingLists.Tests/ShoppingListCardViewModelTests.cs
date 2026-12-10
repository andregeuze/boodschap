using Boodschap.Features.ShoppingLists.Domain;
using Boodschap.Mobile.Presentation.ViewModels;

namespace Boodschap.Features.ShoppingLists.Tests;

public sealed class ShoppingListCardViewModelTests
{
	[Fact]
	public void EditingPrefillsBothFieldsAndRequiresANonWhitespaceName()
	{
		var card = new ShoppingListCardViewModel(new ShoppingList
		{
			Name = "Groceries",
			Description = "For dinner"
		}, "{0}/{1}");

		card.BeginEdit();

		Assert.True(card.IsEditing);
		Assert.Equal("Groceries", card.EditableName);
		Assert.Equal("For dinner", card.EditableDescription);
		Assert.True(card.CanSave);
		card.EditableName = "  ";
		Assert.False(card.CanSave);
		card.EditableName = "New name";
		Assert.True(card.CanSave);

		card.EditableDescription = "Unsaved";
		card.CancelEdit();
		card.BeginEdit();
		Assert.Equal("Groceries", card.EditableName);
		Assert.Equal("For dinner", card.EditableDescription);
	}

	[Fact]
	public void RefreshUpdatesTheCardWithoutOverwritingAnEdit()
	{
		var card = new ShoppingListCardViewModel(new ShoppingList
		{
			Id = 1,
			Name = "Groceries",
			Description = "For dinner"
		}, "{0}/{1}");
		card.BeginEdit();
		card.EditableName = "Draft name";
		card.EditableDescription = "Draft description";
		var changedProperties = new List<string?>();
		card.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

		card.UpdateList(new ShoppingList
		{
			Id = 1,
			Name = "Updated elsewhere",
			Description = "Updated description"
		});

		Assert.True(card.IsEditing);
		Assert.Equal("Draft name", card.EditableName);
		Assert.Equal("Draft description", card.EditableDescription);
		Assert.Equal("Updated elsewhere", card.Name);
		Assert.Equal("Updated description", card.Description);
		Assert.Contains(nameof(card.Name), changedProperties);
		Assert.Contains(nameof(card.Description), changedProperties);
	}
}
