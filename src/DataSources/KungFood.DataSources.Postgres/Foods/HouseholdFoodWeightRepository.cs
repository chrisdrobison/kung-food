using KungFood.Domain.Foods;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Foods;

internal sealed class HouseholdFoodWeightRepository(KungFoodDbContext db)
    : IHouseholdFoodWeightRepository
{
    public async Task<IReadOnlyList<Domain.Foods.HouseholdFoodWeight>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .HouseholdFoodWeights.AsNoTracking()
                            .Where(w => w.HouseholdId == householdId)
                            .OrderBy(w => w.FoodId)
                            .ThenBy(w => w.Measure)
                            .ThenBy(w => w.Preparation)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(w => new Domain.Foods.HouseholdFoodWeight(
                w.FoodId,
                w.Measure,
                w.Preparation,
                ExactDecimal.FromDecimal(w.Grams)
            )),
        ];

    public Task SaveAsync(
        Guid householdId,
        Domain.Foods.HouseholdFoodWeight weight,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await LockAsync(householdId, weight.FoodId, cancellationToken);
                await RemoveRowsAsync(
                    householdId,
                    weight.FoodId,
                    weight.Measure,
                    weight.Preparation,
                    cancellationToken
                );
                db.HouseholdFoodWeights.Add(
                    new HouseholdFoodWeight
                    {
                        HouseholdId = householdId,
                        Id = Guid.CreateVersion7(),
                        FoodId = weight.FoodId,
                        Measure = weight.Measure,
                        Preparation = weight.Preparation,
                        Grams = ExactDecimal.ToDecimal(weight.Grams),
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    public Task RemoveAsync(
        Guid householdId,
        string foodId,
        string measure,
        string? preparation,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await LockAsync(householdId, foodId, cancellationToken);
                await RemoveRowsAsync(householdId, foodId, measure, preparation, cancellationToken);
                return true;
            },
            cancellationToken
        );

    private Task LockAsync(Guid householdId, string foodId, CancellationToken cancellationToken)
    {
        var key = $"household-food-weight:{householdId}:{foodId}";
        return db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
            cancellationToken
        );
    }

    private Task RemoveRowsAsync(
        Guid householdId,
        string foodId,
        string measure,
        string? preparation,
        CancellationToken cancellationToken
    )
    {
        var volume = PortionMeasures.IsVolume(measure);
        string[] volumeMeasures = [.. PortionMeasures.Volume];
        return db
            .HouseholdFoodWeights.Where(w =>
                w.HouseholdId == householdId
                && w.FoodId == foodId
                && w.Preparation == preparation
                && (volume ? volumeMeasures.Contains(w.Measure) : w.Measure == measure)
            )
            .ExecuteDeleteAsync(cancellationToken);
    }
}
