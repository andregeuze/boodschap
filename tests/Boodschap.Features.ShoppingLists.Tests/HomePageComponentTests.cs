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
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.ShoppingLists.Tests;

public sealed class HomePageComponentTests
{
	[Fact]
	public void Render_ShowsCreateButtonThenActiveListsAndArchivedLists()
	{
		var service = new FakeShoppingListService(
		[
			CreateList(1, "Weekly groceries", archived: false),
			CreateList(2, "Dinner party", archived: false),
			CreateList(3, "Camping weekend", archived: true)
		]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<Home>();

		cut.WaitForAssertion(() =>
		{
			var toggle = cut.Find("button[aria-expanded]");
			Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
			Assert.Equal("Archief (1)", toggle.TextContent.Trim());
			Assert.Equal(2, cut.FindAll("article").Count);
			Assert.DoesNotContain("Camping weekend", cut.Markup);
		});

		cut.Find("button[aria-expanded]").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal("true", cut.Find("button[aria-expanded]").GetAttribute("aria-expanded"));
			Assert.Contains("Weekly groceries", cut.Markup);
			Assert.Contains("Dinner party", cut.Markup);
			Assert.Contains("Camping weekend", cut.Markup);
			Assert.Single(cut.FindAll("section.overflow-visible button[aria-label='Nieuwe lijst toevoegen']"));
			Assert.Single(cut.FindAll("button[aria-label='Weekly groceries bewerken'][title='Bewerken']"));
			Assert.Single(cut.FindAll("button[aria-label='Dinner party bewerken'][title='Bewerken']"));
			Assert.Single(cut.FindAll("button[aria-label='Camping weekend bewerken'][title='Bewerken']"));
			Assert.Single(cut.FindAll("button[aria-label='Weekly groceries archiveren'][title='Archiveren']"));
			Assert.Single(cut.FindAll("button[aria-label='Dinner party archiveren'][title='Archiveren']"));
			Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Archiveren");
			var unarchive = cut.Find("button[aria-label='Camping weekend uit archief halen'][title='Uit archief halen']");
			var remove = cut.Find("button[aria-label='Camping weekend definitief verwijderen'][title='Definitief verwijderen']");
			foreach (var button in new[] { unarchive, remove })
			{
				Assert.Equal(string.Empty, button.TextContent.Trim());
				Assert.NotNull(button.QuerySelector("svg path"));
				Assert.Contains("rounded-full", button.ClassList);
				Assert.Contains("h-10", button.ClassList);
				Assert.Contains("w-10", button.ClassList);
			}
			Assert.Contains("dark:text-rose-300", remove.ClassList);
			Assert.Contains("text-rose-700", remove.ClassList);
			Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() is "Nieuw" or "Archief");

			var cards = cut.FindAll("article");
			Assert.Equal(3, cards.Count);
			Assert.Contains("Dinner party", cards[0].TextContent);
			Assert.Contains("Weekly groceries", cards[1].TextContent);
			Assert.Contains("Camping weekend", cards[2].TextContent);
			Assert.True(
				cut.Markup.IndexOf("Nieuwe lijst toevoegen", StringComparison.Ordinal) <
				cut.Markup.IndexOf("Weekly groceries", StringComparison.Ordinal));
		});
	}

	[Fact]
	public void EditList_UpdatesCardNameAndDescription()
	{
		var service = new FakeShoppingListService([CreateList(1, "Weekly groceries", archived: false)]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<Home>();

		FindButtonByLabel(cut, "Weekly groceries bewerken").Click();
		cut.Find("input[placeholder='Lijstnaam']").Input("Weekly staples");
		cut.Find("input[placeholder='Beschrijving']").Input("Pantry and household staples");
		cut.Find("form").Submit();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal((1, "Weekly staples", "Pantry and household staples"), service.LastUpdatedList);
			Assert.Contains("Weekly staples", cut.Find("h2").TextContent);
			Assert.Contains("Pantry and household staples", cut.Find("article").TextContent);
		});
	}

	[Fact]
	public void ArchiveList_MovesCardToArchivedSection()
	{
		var service = new FakeShoppingListService([CreateList(1, "Weekly groceries", archived: false)]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<Home>();

		FindButtonByLabel(cut, "Weekly groceries archiveren").Click();
		cut.WaitForAssertion(() => Assert.Equal(1, service.LastArchivedListId));
		cut.Find("button[aria-expanded]").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal(1, service.LastArchivedListId);
			Assert.Contains("Weekly groceries", cut.Markup);
			Assert.Contains("Nog geen lijsten in deze weergave.", cut.Markup);
			Assert.Single(cut.FindAll("button[aria-label='Weekly groceries uit archief halen']"));
		});
	}

	[Fact]
	public void UnarchiveList_MovesCardToActiveSection()
	{
		var service = new FakeShoppingListService([CreateList(1, "Camping weekend", archived: true)]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<Home>();

		cut.Find("button[aria-expanded]").Click();
		FindButtonByLabel(cut, "Camping weekend uit archief halen").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal(1, service.LastUnarchivedListId);
			Assert.Contains("Camping weekend", cut.Markup);
			Assert.Single(cut.FindAll("button[aria-label='Camping weekend archiveren']"));
			Assert.Empty(cut.FindAll("button[title='Uit archief halen']"));
			Assert.Empty(cut.FindAll("button[title='Definitief verwijderen']"));
		});
	}

	[Fact]
	public void CreateList_NavigatesToCreatedList()
	{
		var service = new FakeShoppingListService();

		using var context = CreateContext(service, new StoreChangeNotifier());
		var navigation = context.Services.GetRequiredService<NavigationManager>();
		var cut = context.Render<Home>();

		FindButtonByLabel(cut, "Nieuwe lijst toevoegen").Click();

		cut.WaitForElement("#new-list-name");
		cut.Find("#new-list-name").Input("Weekend groceries");
		cut.Find("#new-list-description").Input("Snacks and breakfast for the weekend.");
		cut.Find("form").Submit();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal("Weekend groceries", service.LastCreatedListName);
			Assert.Equal("Snacks and breakfast for the weekend.", service.LastCreatedListDescription);
			Assert.Equal("http://localhost/lists/1", navigation.Uri);
		});
	}

	[Fact]
	public void RemoveArchivedList_RemovesCardWhenServiceSucceeds()
	{
		var service = new FakeShoppingListService([CreateList(7, "Camping weekend", archived: true)]);

		using var context = CreateContext(service, new StoreChangeNotifier());
		var cut = context.Render<Home>();

		cut.Find("button[aria-expanded]").Click();
		cut.WaitForAssertion(() => Assert.Contains("Camping weekend", cut.Markup));

		FindButtonByLabel(cut, "Camping weekend definitief verwijderen").Click();

		cut.WaitForAssertion(() =>
		{
			Assert.Equal(7, service.LastRemovedArchivedListId);
			Assert.DoesNotContain("Camping weekend", cut.Markup);
			Assert.Contains("Nog geen lijsten in deze weergave.", cut.Markup);
		});
	}

	[Fact]
	public async Task StoreChange_RefreshesVisibleLists()
	{
		var notifier = new StoreChangeNotifier();
		var service = new FakeShoppingListService([CreateList(1, "Weekly groceries", archived: false)]);

		using var context = CreateContext(service, notifier);
		var cut = context.Render<Home>();

		cut.WaitForAssertion(() => Assert.DoesNotContain("Dinner party", cut.Markup));

		service.ReplaceLists(
			CreateList(1, "Weekly groceries", archived: false),
			CreateList(2, "Dinner party", archived: false));

		await notifier.NotifyChangedAsync(new StoreChange(null));

		cut.WaitForAssertion(() => Assert.Contains("Dinner party", cut.Markup));
	}

	private static BunitContext CreateContext(IShoppingListService shoppingLists, StoreChangeNotifier notifier)
	{
		var culture = CultureInfo.GetCultureInfo("nl-NL");
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;

		var context = new BunitContext();
		context.Services.AddLocalization(options => options.ResourcesPath = "Resources");
		context.Services.AddSingleton<IShoppingListService>(shoppingLists);
		context.Services.AddSingleton(notifier);
		return context;
	}

	private static IElement FindButtonByLabel<TComponent>(IRenderedComponent<TComponent> renderedFragment, string label)
		where TComponent : IComponent
	{
		return renderedFragment.FindAll("button").Single(button => string.Equals(button.GetAttribute("aria-label"), label, StringComparison.Ordinal));
	}

	private static ShoppingList CreateList(int id, string name, bool archived)
	{
		return new ShoppingList
		{
			Id = id,
			Name = name,
			Description = $"{name} description",
			Archived = archived,
			SortOrder = id,
			Items =
			[
				new() { Id = (id * 10) + 1, ShoppingListId = id, Name = "Milk", SortOrder = 0 },
				new() { Id = (id * 10) + 2, ShoppingListId = id, Name = "Eggs", IsDone = true, SortOrder = 1 }
			]
		};
	}
}
