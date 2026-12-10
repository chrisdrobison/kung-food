using KungFood.Domain.Foods;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>The catalogue as the repository's seed file defines it, held in memory: what the Postgres adapter holds after the migrator has loaded the same file.</summary>
public sealed class InMemoryFoodCatalogue(FoodCatalogue? catalogue = null) : IFoodCatalogue
{
    public static FoodCatalogue Seeded { get; } = FoodSeed.Catalogue();

    private readonly FoodCatalogue _catalogue = catalogue ?? Seeded;

    public Task<FoodCatalogue> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_catalogue);
}
