using KungFood.Domain.Foods;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.DataSources.Postgres.Foods;

// The catalogue changes only when the migrator runs, so it is read once per process and kept. A failed read is not kept.
internal sealed class PostgresFoodCatalogue(IServiceScopeFactory scopes) : IFoodCatalogue
{
    private readonly SemaphoreSlim _loading = new(1, 1);
    private FoodCatalogue? _loaded;

    public async Task<FoodCatalogue> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_loaded is { } kept)
            return kept;

        await _loading.WaitAsync(cancellationToken);
        try
        {
            return _loaded ??= await ReadAsync(cancellationToken);
        }
        finally
        {
            _loading.Release();
        }
    }

    private async Task<FoodCatalogue> ReadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        var rows = await db
            .Foods.AsNoTracking()
            .Include(f => f.Names)
            .Include(f => f.Portions)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        return new FoodCatalogue(
            rows.Select(f => new Domain.Foods.Food(
                f.Id,
                f.Name,
                [.. f.Names.OrderBy(n => n.Position).Select(n => n.Name)],
                f.Category,
                f.Aisle
            )
            {
                FdcId = f.FdcId,
                Unsized = f.Unsized,
                ScaleMode = f.ScaleMode,
                Nutrients = f.ToNutrients(),
                Portions =
                [
                    .. f
                        .Portions.OrderBy(p => p.Position)
                        .Select(p => new Domain.Foods.FoodPortion(
                            p.Measure,
                            p.Preparation,
                            ExactDecimal.FromDecimal(p.Amount),
                            ExactDecimal.FromDecimal(p.Grams),
                            p.Source
                        )),
                ],
            })
        );
    }
}
