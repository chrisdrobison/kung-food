using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Households;

internal sealed class HouseholdDeletionRepository(KungFoodDbContext db)
    : IHouseholdDeletionRepository
{
    public Task<Domain.Households.HouseholdDeletionPreview?> PreviewAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var name = await db
                    .Households.AsNoTracking()
                    .Where(h => h.Id == householdId)
                    .Select(h => h.Name)
                    .FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return null;

                return new Domain.Households.HouseholdDeletionPreview(
                    name,
                    await db.HouseholdMembers.CountAsync(
                        m => m.HouseholdId == householdId,
                        cancellationToken
                    ),
                    await db.Recipes.CountAsync(
                        r => r.HouseholdId == householdId,
                        cancellationToken
                    ),
                    await db.RecipePhotos.CountAsync(
                        p => p.HouseholdId == householdId,
                        cancellationToken
                    ),
                    await db
                        .StoredBlobs.Where(b => b.HouseholdId == householdId)
                        .SumAsync(b => (long?)b.Bytes, cancellationToken)
                        ?? 0L
                );
            },
            cancellationToken
        );

    public Task<bool> RequestDeletionAsync(
        Guid householdId,
        Guid ownerId,
        string deletedBy,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"""SELECT "AccountId" FROM "HouseholdMembers" WHERE "HouseholdId" = {householdId} ORDER BY "AccountId" FOR UPDATE""",
                    cancellationToken
                );
                var household = await db
                    .Households.AsNoTracking()
                    .Where(h => h.Id == householdId)
                    .Select(h => new { h.Name, h.DeletingAt })
                    .FirstOrDefaultAsync(cancellationToken);
                if (
                    household is null
                    || !await db.HouseholdMembers.AnyAsync(
                        m =>
                            m.HouseholdId == householdId
                            && m.AccountId == ownerId
                            && m.Role == Domain.Households.HouseholdRole.Owner,
                        cancellationToken
                    )
                )
                    return false;

                if (household.DeletingAt is null)
                {
                    var others = await db
                        .HouseholdMembers.AsNoTracking()
                        .Where(m => m.HouseholdId == householdId && m.AccountId != ownerId)
                        .Select(m => m.AccountId)
                        .ToListAsync(cancellationToken);
                    db.HouseholdDeletionNotices.AddRange(
                        others.Select(accountId => new HouseholdDeletionNotice
                        {
                            Id = Guid.NewGuid(),
                            AccountId = accountId,
                            HouseholdName = household.Name,
                            DeletedBy = deletedBy,
                            DeletedAt = at,
                        })
                    );
                    await db.SaveChangesAsync(cancellationToken);
                }

                await db
                    .Households.Where(h => h.Id == householdId)
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(h => h.SuspendedAt, h => h.SuspendedAt ?? at)
                                .SetProperty(h => h.DeletingAt, h => h.DeletingAt ?? at),
                        cancellationToken
                    );
                return true;
            },
            cancellationToken
        );
}
