using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Boodschap.Features.ShoppingLists.Application;
using Boodschap.Features.ShoppingLists.Domain;
using Boodschap.Features.ShoppingLists.Presentation.Pages;
using Boodschap.Features.ShoppingLists.Tests.Testing;
using Boodschap.Shared.Realtime;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.ShoppingLists.Tests;

public sealed class ShoppingListPageComponentTests
{
	[Fact]
	public void Render_ShowsOpenItemsAndCollapsesCheckedItems()
	{
		var service = new FakeShoppingListService([CreateActiveList()]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.WaitForAssertion(() =>
		{
			var pageHeader = cut.Find("header");
			var backButton = cut.Find("button[aria-label='Terug']");

			Assert.Equal("Weekly groceries", pageHeader.QuerySelector("h1")?.TextContent.Trim());
			Assert.Contains("Fresh produce, dairy, and pantry basics.", pageHeader.TextContent);
			Assert.NotNull(backButton.QuerySelector("svg"));
			Assert.Contains("bg-emerald-400", backButton.ClassList);
			Assert.Equal("Afgevinkt (1)", cut.Find("h2 button").TextContent.Trim());
			Assert.Equal("false", cut.Find("h2 button").GetAttribute("aria-expanded"));
			Assert.Contains("Milk", cut.Markup);
			Assert.Contains("Coffee", cut.Markup);
			Assert.DoesNotContain("Eggs", cut.Markup);
			Assert.DoesNotContain(">Archiveren</button>", cut.Markup);
			Assert.DoesNotContain(">Hernoemen</button>", cut.Markup);
			Assert.DoesNotContain("Boodschappen filteren", cut.Markup);
		});

		Assert.DoesNotContain(cut.FindAll("button"), button =>
			button.TextContent.Trim() is "Alles" or "Nodig" or "Gekocht");

		cut.Find("h2 button").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal("true", cut.Find("h2 button").GetAttribute("aria-expanded"));
			Assert.Contains("Eggs", cut.Markup);
		});
	}

	[Fact]
	public void CheckedItems_HideSectionWhenNoItemsAreChecked()
	{
		var list = CreateActiveList();
		list.Items.RemoveAll(item => item.IsDone);
		var service = new FakeShoppingListService([list]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.WaitForAssertion(() =>
		{
			Assert.Contains("Milk", cut.Markup);
			Assert.Empty(cut.FindAll("h2"));
		});
	}

	[Fact]
	public void AddItem_ShowsNewItem()
	{
		var service = new FakeShoppingListService([CreateActiveList()]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.Find("button[aria-label='Nieuwe boodschap']").Click();
		cut.Find("input[placeholder='Boodschap toevoegen']").Input("Bananas");
		FindButton(cut, "Toevoegen").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal((1, "Bananas"), service.LastAddedItem);
			Assert.Contains("Bananas", cut.Markup);
			Assert.Contains("Milk", cut.Markup);
			Assert.Contains("Afgevinkt (1)", cut.Markup);
		});
	}

	[Fact]
	public void KeyboardReorder_HighlightsFirstRowBeforeMovingIntoItsPosition()
	{
		var service = new FakeShoppingListService([CreateActiveList()]);
		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").Click();
		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });

		Assert.Equal("11", cut.Find("[data-reorder-destination]").GetAttribute("data-reorder-item"));
		Assert.Null(service.LastReorderedItem);

		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").Click();

		Assert.Equal((1, 12, 11), service.LastReorderedItem);
		Assert.Equal("12", cut.Find("[data-reorder-item]").GetAttribute("data-reorder-item"));
		Assert.Empty(cut.FindAll("[data-reorder-destination]"));
		Assert.Contains("Coffee staat op positie 1 van 2.", cut.Find("[role='status']").TextContent);
	}

	[Fact]
	public async Task Reorder_RejectsDropsIntoTheOtherSectionAndWhileRenaming()
	{
		var service = new FakeShoppingListService([CreateActiveList()]);
		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.Find("h2 button").Click();
		await cut.Instance.CommitPointerReorder(1, 12, 13);
		Assert.Null(service.LastReorderedItem);

		cut.Find("button[aria-label='Milk bewerken']").Click();
		Assert.All(cut.FindAll("button[data-reorder-grip]"), grip => Assert.True(grip.HasAttribute("disabled")));
		await cut.Instance.CommitPointerReorder(1, 12, 11);
		Assert.Null(service.LastReorderedItem);
	}

	[Fact]
	public void TapReorder_AfterCancellingASelectionUsesTheNextOnes()
	{
		var service = new FakeShoppingListService([CreateActiveList()]);
		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").Click();
		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
		Assert.Null(service.LastReorderedItem);
		Assert.Empty(cut.FindAll("[data-reorder-selected]"));

		cut.Find("[data-reorder-item='11'] button[data-reorder-grip]").Click();
		cut.Find("[data-reorder-item='12'] button[data-reorder-grip]").Click();

		Assert.Equal((1, 11, 12), service.LastReorderedItem);
		Assert.Equal("12", cut.Find("[data-reorder-item]").GetAttribute("data-reorder-item"));
	}

	[Fact]
	public void BackButton_UsesUnifiedOverviewForArchivedLists()
	{
		var service = new FakeShoppingListService([CreateArchivedList()]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var navigation = context.Services.GetRequiredService<NavigationManager>();
		var cut = context.Render<ShoppingListPage>(parameters => parameters.Add(page => page.Id, 1));

		cut.Find("button[aria-label='Terug']").Click();

		cut.WaitForAssertion(() => Assert.Equal("http://localhost/", navigation.Uri));
	}

	private static BunitContext CreateContext(IShoppingListService shoppingLists, StoreChangeNotifier notifier)
	{
		var culture = CultureInfo.GetCultureInfo("nl-NL");
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;

		var context = new BunitContext();
		var module = context.JSInterop.SetupModule("./_content/Boodschap.Features.ShoppingLists/Presentation/Pages/ShoppingListPage.razor.js");
		var connection = module.SetupModule("connect", _ => true);
		connection.SetupVoid("disconnect").SetVoidResult();
		module.SetupVoid("focusGrip", _ => true).SetVoidResult();
		context.Services.AddLocalization(options => options.ResourcesPath = "Resources");
		context.Services.AddSingleton<IShoppingListService>(shoppingLists);
		context.Services.AddSingleton(notifier);
		return context;
	}

	private static IElement FindButton<TComponent>(IRenderedComponent<TComponent> renderedFragment, string text)
		where TComponent : IComponent
	{
		return renderedFragment.FindAll("button").Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
	}

	private static ShoppingList CreateActiveList()
	{
		return new ShoppingList
		{
			Id = 1,
			Name = "Weekly groceries",
			Description = "Fresh produce, dairy, and pantry basics.",
			Archived = false,
			SortOrder = 0,
			Items =
			[
				new() { Id = 11, ShoppingListId = 1, Name = "Milk", SortOrder = 0 },
				new() { Id = 12, ShoppingListId = 1, Name = "Coffee", SortOrder = 1 },
				new() { Id = 13, ShoppingListId = 1, Name = "Eggs", IsDone = true, SortOrder = 2 }
			]
		};
	}

	private static ShoppingList CreateArchivedList()
	{
		var shoppingList = CreateActiveList();
		shoppingList.Name = "Camping weekend";
		shoppingList.Archived = true;
		foreach (var item in shoppingList.Items)
		{
			item.IsDone = true;
		}

		return shoppingList;
	}
}
