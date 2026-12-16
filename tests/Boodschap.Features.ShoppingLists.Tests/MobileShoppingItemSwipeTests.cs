using Boodschap.Features.ShoppingLists.Domain;
using Boodschap.Mobile.Presentation.ViewModels;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;

namespace Boodschap.Features.ShoppingLists.Tests;

public sealed class MobileShoppingItemSwipeTests
{
	[Fact]
	public void SwipeActionsAreClampedAndOnlyOneItemCanRemainOpen()
	{
		var first = CreateItem("Havermelk");
		var second = CreateItem("Tomaten");
		var viewModel = CreateDetailViewModel();
		viewModel.SetList(
			new ShoppingList { Name = "Boodschappen" },
			[first, second],
			"0/2");

		viewModel.SetItemSwipeOpen(first, true);
		Assert.Equal(-ShoppingListDetailViewModel.ItemActionRevealWidth, first.ActionSurfaceTranslationX);

		viewModel.UpdateItemSwipe(second, -80);
		Assert.Equal(0, first.ActionSurfaceTranslationX);
		Assert.Equal(-80, second.ActionSurfaceTranslationX);

		viewModel.UpdateItemSwipe(second, -200);
		Assert.Equal(-ShoppingListDetailViewModel.ItemActionRevealWidth, second.ActionSurfaceTranslationX);

		viewModel.SetItemSwipeOpen(second, false);
		Assert.Equal(0, second.ActionSurfaceTranslationX);
	}

	[Fact]
	public void SwipeOffsetResetsWhenTheDisplayedListChanges()
	{
		var item = CreateItem("Havermelk");
		var viewModel = CreateDetailViewModel();
		viewModel.SetList(new ShoppingList { Name = "Boodschappen" }, [item], "0/1");
		viewModel.SetItemSwipeOpen(item, true);

		viewModel.SetList(new ShoppingList { Name = "Nieuwe lijst" }, [CreateItem("Tomaten")], "0/1");

		Assert.Equal(0, item.ActionSurfaceTranslationX);
	}

	private static ShoppingItemViewModel CreateItem(string name) =>
		new(new ShoppingListItem { Name = name }, "{0} verplaatsen", "{0} bewerken", "{0} verwijderen");

	private static ShoppingListDetailViewModel CreateDetailViewModel() =>
		new(
			new TestStringLocalizer(),
			() => Task.CompletedTask,
			() => Task.CompletedTask,
			() => Task.CompletedTask,
			() => Task.CompletedTask,
			(_, _) => Task.CompletedTask,
			_ => Task.CompletedTask,
			_ => Task.CompletedTask,
			(_, _) => Task.CompletedTask);

	private sealed class TestStringLocalizer : IStringLocalizer<AppStrings>
	{
		public LocalizedString this[string name] => new(name, name);

		public LocalizedString this[string name, params object[] arguments] =>
			new(name, string.Format(name, arguments));

		public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
	}
}
