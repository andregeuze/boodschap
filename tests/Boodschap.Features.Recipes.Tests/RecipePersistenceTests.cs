using Boodschap.Features.Recipes.Application;
using Boodschap.Features.Recipes.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.Recipes.Tests;

public sealed class RecipePersistenceTests : IAsyncLifetime
{
	private readonly string path = Path.Combine(Path.GetTempPath(), $"boodschap-recipes-{Guid.NewGuid():N}.db");
	private ServiceProvider services = null!;

	public async Task InitializeAsync()
	{
		var collection = new ServiceCollection();
		collection.AddDbContextFactory<RecipesDbContext>(options => options.UseSqlite($"Data Source={path};Pooling=False",
			sqlite => sqlite.MigrationsHistoryTable(RecipesDbContext.MigrationsHistoryTableName)));
		services = collection.BuildServiceProvider();
		await using var db = await services.GetRequiredService<IDbContextFactory<RecipesDbContext>>().CreateDbContextAsync();
		await db.Database.ExecuteSqlRawAsync("CREATE TABLE OtherFeature (Id INTEGER PRIMARY KEY)");
		await RecipesInitializer.InitializeAsync(services);
	}

	[Fact]
	public async Task CreateAndUpdate_ArePersistedAcrossFreshServicesWithoutDuplicatingIngredients()
	{
		var photo = new RecipePhoto("image/png", [137, 80, 78, 71]);
		var created = await CreateService().CreateRecipeAsync(new("  Soep  ",
			[new(1, "Tomaat", true), new(2, "Ui")], photo, 4, "Snijd de tomaten.\nKook de soep."));

		var loaded = await CreateService().GetRecipeAsync(created.Id);
		Assert.NotNull(loaded);
		Assert.Equal("Soep", loaded.Title);
		Assert.Equal(photo.Bytes, loaded.Photo!.Bytes);
		Assert.Equal(["Tomaat", "Ui"], loaded.Ingredients.Select(ingredient => ingredient.Name));
		Assert.True(loaded.Ingredients[0].IsChecked);
		Assert.Equal(4, loaded.Servings);
		Assert.Equal("Snijd de tomaten.\nKook de soep.", loaded.Instructions);

		await CreateService().UpdateRecipeAsync(created.Id, new("Groentesoep",
			[new(1, "Wortel"), new(2, "Ui", true)], null, 2, "Voeg wortel toe."));
		var updated = await CreateService().GetRecipeAsync(created.Id);
		Assert.NotNull(updated);
		Assert.Equal("Groentesoep", updated.Title);
		Assert.Null(updated.Photo);
		Assert.Equal(["Wortel", "Ui"], updated.Ingredients.Select(ingredient => ingredient.Name));
		Assert.True(updated.Ingredients[1].IsChecked);
		Assert.Equal(2, updated.Servings);
		Assert.Equal("Voeg wortel toe.", updated.Instructions);
		Assert.Equal(2, (await CreateService().GetRecipesAsync()).Single().IngredientCount);

		await using var db = await services.GetRequiredService<IDbContextFactory<RecipesDbContext>>().CreateDbContextAsync();
		Assert.Equal(2, await db.Set<Domain.Ingredient>().CountAsync());
		await db.Database.ExecuteSqlRawAsync("INSERT INTO OtherFeature (Id) VALUES (1)");
	}

	[Fact]
	public async Task Upgrade_PreservesExistingRecipesAndAssignsSafeDefaults()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<RecipesDbContext>()
			.UseSqlite(connection, sqlite => sqlite.MigrationsHistoryTable(RecipesDbContext.MigrationsHistoryTableName))
			.Options;
		await using var db = new RecipesDbContext(options);
		await db.GetService<IMigrator>().MigrateAsync("20261210150142_InitialRecipes");
		await db.Database.ExecuteSqlRawAsync("INSERT INTO Recipes (Id, Title) VALUES (1, 'Soep')");
		await db.Database.ExecuteSqlRawAsync("INSERT INTO RecipeIngredients (RecipeId, Name, IsChecked, Position) VALUES (1, 'Ui', 0, 0)");

		await db.Database.MigrateAsync();

		var recipe = await db.Recipes.Include(value => value.Ingredients).SingleAsync();
		Assert.Equal("Soep", recipe.Title);
		Assert.Equal("Ui", recipe.Ingredients.Single().Name);
		Assert.Equal(1, recipe.Servings);
		Assert.Equal(string.Empty, recipe.Instructions);
	}

	[Fact]
	public async Task LegacyUpdate_PreservesOmittedDetails_AndExplicitEmptyInstructionsClearsThem()
	{
		var service = CreateService();
		var saved = await service.CreateRecipeAsync(new("Soep", [], null, 4, "Koken"));

		await service.UpdateRecipeAsync(saved.Id, new("Andere soep", [], null));
		var unchanged = await service.GetRecipeAsync(saved.Id);
		Assert.Equal(4, unchanged!.Servings);
		Assert.Equal("Koken", unchanged.Instructions);

		await service.UpdateRecipeAsync(saved.Id, new("Andere soep", [], null, 1, ""));
		var cleared = await service.GetRecipeAsync(saved.Id);
		Assert.Equal(1, cleared!.Servings);
		Assert.Equal(string.Empty, cleared.Instructions);
	}

	[Fact]
	public async Task InvalidRecipeDetails_AreRejectedWithoutChangingStoredValues()
	{
		var service = CreateService();
		var saved = await service.CreateRecipeAsync(new("Soep", [], null, 100, new string('a', 10000)));
		foreach (var servings in new[] { 0, 101, -1 })
		{
			await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateRecipeAsync(saved.Id, new("Soep", [], null, servings, "")));
		}
		await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateRecipeAsync(saved.Id, new("Soep", [], null, 1, new string('a', 10001))));

		var loaded = await service.GetRecipeAsync(saved.Id);
		Assert.Equal(100, loaded!.Servings);
		Assert.Equal(10000, loaded.Instructions.Length);
	}

	[Fact]
	public async Task InvalidUpdate_DoesNotChangeSavedRecipe_AndMissingRecipeReturnsNull()
	{
		var service = CreateService();
		var saved = await service.CreateRecipeAsync(new("Soep", [new(1, "Ui")], null));
		await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateRecipeAsync(saved.Id, new(" ", [], null)));
		await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateRecipeAsync(saved.Id,
			new("Soep", [new(1, "Ui"), new(2, " ui ")], null)));

		Assert.Equal("Ui", (await service.GetRecipeAsync(saved.Id))!.Ingredients.Single().Name);
		Assert.Null(await service.UpdateRecipeAsync(int.MaxValue, new("Geen recept", [], null)));
		Assert.Single(await service.GetRecipesAsync());
	}

	[Fact]
	public async Task InvalidPhotoAndOverlongIngredient_AreRejectedBeforeStorage()
	{
		var service = CreateService();
		await Assert.ThrowsAsync<ArgumentException>(() => service.CreateRecipeAsync(
			new("Soep", [], new RecipePhoto("image/gif", [1]))));
		await Assert.ThrowsAsync<ArgumentException>(() => service.CreateRecipeAsync(
			new("Soep", [], new RecipePhoto("image/png", new byte[RecipePhoto.MaxBytes + 1]))));
		await Assert.ThrowsAsync<ArgumentException>(() => service.CreateRecipeAsync(
			new("Soep", [new(1, new string('a', 161))], null)));
		Assert.Empty(await service.GetRecipesAsync());
	}

	private RecipeService CreateService() =>
		new(new RecipeRepository(services.GetRequiredService<IDbContextFactory<RecipesDbContext>>()));

	public async Task DisposeAsync()
	{
		await services.DisposeAsync();
		foreach (var file in new[] { path, path + "-shm", path + "-wal" })
		{
			File.Delete(file);
		}
	}
}
