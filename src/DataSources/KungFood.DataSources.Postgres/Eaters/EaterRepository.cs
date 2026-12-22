using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Eaters;

internal sealed class EaterRepository(KungFoodDbContext db) : IEaterRepository
{
    public async Task<IReadOnlyList<Domain.Eaters.Eater>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Eaters.AsNoTracking()
                            .Include(e => e.FoodExclusions)
                            .Where(e => e.HouseholdId == householdId)
                            .OrderBy(e => e.Id)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(e => e.ToDomain()),
        ];

    public async Task<Domain.Eaters.Eater?> FindAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .Eaters.AsNoTracking()
                        .Include(e => e.FoodExclusions)
                        .FirstOrDefaultAsync(
                            e => e.HouseholdId == householdId && e.Id == eaterId,
                            cancellationToken
                        ),
                cancellationToken
            )
        )?.ToDomain();

    public Task SaveAsync(
        Guid householdId,
        Domain.Eaters.Eater eater,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var row = eater.ToRow(householdId);
                if (
                    await db
                        .Eaters.Include(e => e.FoodExclusions)
                        .FirstOrDefaultAsync(
                            e => e.HouseholdId == householdId && e.Id == eater.Id,
                            cancellationToken
                        ) is
                    { } existing
                )
                {
                    db.Entry(existing).CurrentValues.SetValues(row);
                    var kept = row.FoodExclusions.ToDictionary(f => f.FoodId);
                    foreach (var old in existing.FoodExclusions.ToList())
                        if (kept.TryGetValue(old.FoodId, out var changed))
                            old.Kind = changed.Kind;
                        else
                            db.Remove(old);
                    var had = existing.FoodExclusions.Select(f => f.FoodId).ToHashSet();
                    foreach (var added in row.FoodExclusions.Where(f => !had.Contains(f.FoodId)))
                        existing.FoodExclusions.Add(added);
                }
                else
                {
                    db.Eaters.Add(row);
                }

                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Eaters.Where(e => e.HouseholdId == householdId && e.Id == eaterId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;
}
