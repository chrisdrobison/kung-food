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
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Eaters.AsNoTracking()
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
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Eaters.AsNoTracking()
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
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                var row = eater.ToRow(householdId);
                if (
                    await db.Eaters.FindAsync([householdId, eater.Id], cancellationToken) is
                    { } existing
                )
                    db.Entry(existing).CurrentValues.SetValues(row);
                else
                    db.Eaters.Add(row);

                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Eaters.Where(e => e.HouseholdId == householdId && e.Id == eaterId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;
}
