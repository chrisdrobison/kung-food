using KungFood.Domain.Foods;

namespace KungFood.Repositories;

/// <summary>
/// The foods every household shares, with their other names. Reference data: it holds no household data and only the migrator
/// changes it, so an adapter loads it once and keeps it in memory.
/// </summary>
public interface IFoodCatalogue
{
    /// <summary>The catalogue, loaded on first use.</summary>
    Task<FoodCatalogue> GetAsync(CancellationToken cancellationToken = default);
}
