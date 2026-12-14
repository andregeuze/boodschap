using Microsoft.EntityFrameworkCore;

namespace Boodschap.Features.Recipes.Infrastructure.Persistence;

public static class RecipesInitializer
{
	public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
	{
		await using var scope = services.CreateAsyncScope();
		var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<RecipesDbContext>>();
		await using var db = await factory.CreateDbContextAsync(cancellationToken);
		await db.Database.MigrateAsync(cancellationToken);
	}
}
