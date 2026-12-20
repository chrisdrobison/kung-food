using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Households;

internal sealed class HouseholdRepository(KungFoodDbContext db) : IHouseholdRepository
{
    public async Task<Domain.Households.Household?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Households.AsNoTracking()
                        .Include(h => h.Members)
                            .ThenInclude(m => m.Account)
                        .FirstOrDefaultAsync(h => h.Id == householdId, cancellationToken),
                cancellationToken
            )
        )?.ToDomain();

    public Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db.HouseholdMembers.AnyAsync(
                    m =>
                        m.HouseholdId == householdId
                        && m.AccountId == accountId
                        && m.Account.DisabledAt == null,
                    cancellationToken
                ),
            cancellationToken
        );

    public Task<bool> IsSuspendedAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db.Households.AnyAsync(
                    h => h.Id == householdId && h.SuspendedAt != null,
                    cancellationToken
                ),
            cancellationToken
        );

    public async Task<IReadOnlyList<Domain.Households.Household>> ForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        var ids = await db
            .HouseholdMembers.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.AccountId == accountId)
            .Select(m => m.HouseholdId)
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);

        var households = new List<Domain.Households.Household>();
        foreach (var id in ids)
            if (await FindAsync(id, cancellationToken) is { } household)
                households.Add(household);

        return households;
    }

    public Task RenameAsync(
        Guid householdId,
        string name,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Households.Where(h => h.Id == householdId)
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(h => h.Name, name),
                        cancellationToken
                    ),
            cancellationToken
        );

    public Task MakeOwnerAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .HouseholdMembers.Where(m =>
                        m.HouseholdId == householdId && m.AccountId == accountId
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(m => m.Role, Domain.Households.HouseholdRole.Owner),
                        cancellationToken
                    ),
            cancellationToken
        );

    public Task<bool> StepDownAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"""SELECT "AccountId" FROM "HouseholdMembers" WHERE "HouseholdId" = {householdId} ORDER BY "AccountId" FOR UPDATE""",
                    cancellationToken
                );
                var otherOwners = await db.HouseholdMembers.CountAsync(
                    m =>
                        m.HouseholdId == householdId
                        && m.AccountId != accountId
                        && m.Role == Domain.Households.HouseholdRole.Owner,
                    cancellationToken
                );
                if (otherOwners == 0)
                    return false;

                var changed = await db
                    .HouseholdMembers.Where(m =>
                        m.HouseholdId == householdId
                        && m.AccountId == accountId
                        && m.Role == Domain.Households.HouseholdRole.Owner
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(m => m.Role, Domain.Households.HouseholdRole.Member),
                        cancellationToken
                    );
                return changed > 0;
            },
            cancellationToken
        );
}
