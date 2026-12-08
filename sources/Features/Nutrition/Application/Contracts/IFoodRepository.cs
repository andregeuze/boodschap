using Boodschap.Features.Nutrition.Domain;

namespace Boodschap.Features.Nutrition.Application;

public interface IFoodRepository
{
	Task<IReadOnlyList<Food>> GetFoodsAsync(CancellationToken cancellationToken = default);
	Task<FoodPageResponse> GetFoodPageAsync(int page, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<Food>> SearchFoodsAsync(string query, CancellationToken cancellationToken = default);
	Task UpsertFoodsAsync(IReadOnlyCollection<Food> foods, CancellationToken cancellationToken = default);
}