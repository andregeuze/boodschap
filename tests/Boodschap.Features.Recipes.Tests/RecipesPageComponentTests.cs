using System.Globalization;
using Boodschap.Features.Recipes.Presentation.Pages;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.Recipes.Tests;

public sealed class RecipesPageComponentTests
{
	[Fact]
	public void Render_ShowsSimpleTemporaryDraft()
	{
		using var context = CreateContext();

		var cut = context.Render<RecipesPage>();

		Assert.Contains("tijdelijk concept", cut.Find("section").TextContent);
		Assert.NotNull(cut.Find("#recipe-title"));
		Assert.NotNull(cut.Find("input[type=file]"));
		Assert.Contains("Nog geen ingrediënten.", cut.Find("section").TextContent);
		Assert.DoesNotContain("Zoek met AI", cut.Find("section").TextContent);
	}

	[Fact]
	public void Ingredient_CanBeAddedCheckedAndRemoved()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		cut.Find("#recipe-title").Input("Jachtschotel");
		cut.Find("#recipe-ingredient-input").Input("  2 rode uien  ");
		cut.Find("form").Submit();

		Assert.Equal("Jachtschotel", cut.Find("#recipe-title").GetAttribute("value"));
		Assert.Contains("2 rode uien", cut.Find("li").TextContent);
		cut.Find("input[type=checkbox]").Change(true);
		Assert.Contains("line-through", cut.Find("li span").ClassName);

		cut.Find("button[aria-label='2 rode uien verwijderen']").Click();
		Assert.Empty(cut.FindAll("li"));
		Assert.Contains("Nog geen ingrediënten.", cut.Find("section").TextContent);
	}

	[Fact]
	public void Ingredient_RejectsEmptyAndDuplicateValues()
	{
		using var context = CreateContext();
		var cut = context.Render<RecipesPage>();
		cut.Find("form").Submit();
		Assert.Contains("Vul eerst", cut.Find("[role=alert]").TextContent);

		cut.Find("#recipe-ingredient-input").Input("Tomaat");
		cut.Find("form").Submit();
		cut.Find("#recipe-ingredient-input").Input("  tomaat  ");
		cut.Find("form").Submit();

		Assert.Single(cut.FindAll("li"));
		Assert.Contains("staat al", cut.Find("[role=alert]").TextContent);
	}

	private static BunitContext CreateContext()
	{
		var culture = CultureInfo.GetCultureInfo("nl-NL");
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;

		var context = new BunitContext();
		context.Services.AddLocalization(options => options.ResourcesPath = "Resources");
		return context;
	}
}
