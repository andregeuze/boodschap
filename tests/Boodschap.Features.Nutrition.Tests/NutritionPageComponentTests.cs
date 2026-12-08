using System.Globalization;
using System.Text.Json;
using Bunit;
using Boodschap.Features.Authentication.Application;
using Boodschap.Features.Nutrition.Application;
using Boodschap.Features.Nutrition.Domain;
using Boodschap.Features.Nutrition.Presentation.Pages;
using Boodschap.Shared.Presentation;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.Nutrition.Tests;

public sealed class NutritionPageComponentTests
{
	[Fact]
	public void Render_ShowsImportControlForAdmins()
	{
		using var context = CreateContext(isAdmin: true);

		var cut = context.Render<NutritionPage>();

		cut.WaitForAssertion(() => Assert.Single(cut.FindAll("input[type='file'][aria-label='NEVO-data importeren']")));
	}

	[Fact]
	public void Render_HidesImportControlForNonAdmins()
	{
		using var context = CreateContext(isAdmin: false);

		var cut = context.Render<NutritionPage>();

		cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("input[type='file']")));
	}

	[Fact]
	public void Pagination_NavigatesNumbersAndBoundaries()
	{
		using var context = CreateContext(isAdmin: false, new FakeFoodService(withPages: true));
		var cut = context.Render<NutritionPage>();

		cut.WaitForAssertion(() => Assert.Contains("Food 1", cut.Markup));
		Assert.True(cut.Find("button[aria-label='Eerste pagina']").HasAttribute("disabled"));
		Assert.True(cut.Find("button[aria-label='Vorige pagina']").HasAttribute("disabled"));
		cut.Find("button[aria-label='Pagina 3']").Click();
		cut.WaitForAssertion(() => Assert.Contains("Food 3", cut.Markup));
		Assert.Equal("3", cut.Find("button[aria-current='page']").TextContent);
		Assert.Equal(new[] { "2", "3", "4" }, cut.FindAll("button[aria-label^='Pagina ']").Select(button => button.TextContent));
		cut.Find("button[aria-label='Volgende pagina']").Click();
		cut.WaitForAssertion(() => Assert.Contains("Food 4", cut.Markup));
		cut.Find("button[aria-label='Laatste pagina']").Click();
		cut.WaitForAssertion(() => Assert.Contains("Food 5", cut.Markup));
		Assert.True(cut.Find("button[aria-label='Volgende pagina']").HasAttribute("disabled"));
		Assert.True(cut.Find("button[aria-label='Laatste pagina']").HasAttribute("disabled"));
		cut.Find("button[aria-label='Vorige pagina']").Click();
		cut.WaitForAssertion(() => Assert.Contains("Food 4", cut.Markup));
		cut.Find("button[aria-label='Eerste pagina']").Click();
		cut.WaitForAssertion(() => Assert.Contains("Food 1", cut.Markup));
	}

	[Theory]
	[InlineData(1, 0, "")]
	[InlineData(1, 1, "1")]
	[InlineData(2, 2, "1,2")]
	[InlineData(1, 5, "1,2,3")]
	[InlineData(3, 5, "2,3,4")]
	[InlineData(5, 5, "3,4,5")]
	[InlineData(6, 5, "3,4,5")]
	public void PageWindow_ClampsAroundCurrentPage(int page, int totalPages, string expected)
	{
		Assert.Equal(expected, string.Join(",", PageWindow.GetPages(page, totalPages)));
	}

	[Fact]
	public void FoodPageResponse_RequiresTotalPagesInApiResponse()
	{
		const string response = """{"page":1,"items":[],"hasNextPage":false}""";
		var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

		Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<FoodPageResponse>(response, options));
	}

	private static BunitContext CreateContext(bool isAdmin, FakeFoodService? service = null)
	{
		var culture = CultureInfo.GetCultureInfo("nl-NL");
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;

		var context = new BunitContext();
		context.Services.AddLocalization(options => options.ResourcesPath = "Resources");
		context.Services.AddSingleton<IFoodService>(service ?? new FakeFoodService());
		context.Services.AddSingleton<ICurrentUserAccessor>(new FakeCurrentUserAccessor(isAdmin));
		return context;
	}

	private sealed class FakeCurrentUserAccessor(bool isAdmin) : ICurrentUserAccessor
	{
		private readonly CurrentUser currentUser = new(
			LocalUserId: 1,
			Id: "local:1",
			DisplayName: isAdmin ? "Admin" : "User",
			Email: null,
			IsAdmin: isAdmin);

		public Task<CurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult<CurrentUser?>(currentUser);
		}

		public Task<CurrentUser> GetRequiredCurrentUserAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(currentUser);
		}
	}

	private sealed class FakeFoodService(bool withPages = false) : IFoodService
	{
		public Task<IReadOnlyList<Food>> GetFoodsAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult<IReadOnlyList<Food>>([]);
		}

		public Task<FoodPageResponse> GetFoodPageAsync(int page, CancellationToken cancellationToken = default)
		{
			FoodSummaryResponse[] items = withPages
				? [new FoodSummaryResponse(page.ToString(), $"Food {page}", 1, 2, 3, 4, 5)]
				: [];
			return Task.FromResult(new FoodPageResponse(page, items, withPages && page < 5, withPages ? 5 : 0));
		}

		public Task<IReadOnlyList<Food>> SearchFoodsAsync(string query, CancellationToken cancellationToken = default)
		{
			return Task.FromResult<IReadOnlyList<Food>>([]);
		}

		public Task<FoodImportResult> ImportNevoDetailsAsync(Stream source, CancellationToken cancellationToken = default)
		{
			return Task.FromResult(new FoodImportResult(0));
		}
	}
}