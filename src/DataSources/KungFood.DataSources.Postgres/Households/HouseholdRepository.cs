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
                    m => m.HouseholdId == householdId && m.AccountId == accountId,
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
}
