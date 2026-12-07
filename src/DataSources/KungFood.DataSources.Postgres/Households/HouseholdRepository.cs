using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Households;

internal sealed class HouseholdRepository(KungFoodDbContext db) : IHouseholdRepository
{
    public async Task<Domain.Households.Household?> FindAsync(Guid householdId, CancellationToken cancellationToken = default) =>
        (await db.Households.AsNoTracking()
            .Include(h => h.Members).ThenInclude(m => m.Account)
            .FirstOrDefaultAsync(h => h.Id == householdId, cancellationToken))?.ToDomain();

    public Task<bool> IsMemberAsync(Guid householdId, Guid accountId, CancellationToken cancellationToken = default) =>
        db.HouseholdMembers.AnyAsync(m => m.HouseholdId == householdId && m.AccountId == accountId, cancellationToken);

    public async Task<IReadOnlyList<Domain.Households.Household>> ForAccountAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        [.. (await db.Households.AsNoTracking()
                .Include(h => h.Members).ThenInclude(m => m.Account)
                .Where(h => h.Members.Any(m => m.AccountId == accountId))
                .OrderBy(h => h.Id)
                .ToListAsync(cancellationToken))
            .Select(h => h.ToDomain())];
}
