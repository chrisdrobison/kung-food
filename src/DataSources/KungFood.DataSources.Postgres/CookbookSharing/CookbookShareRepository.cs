using KungFood.Domain.CookbookSharing;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.CookbookSharing;

internal sealed class CookbookShareRepository(KungFoodDbContext db) : ICookbookShareRepository
{
    public Task AddAsync(
        Guid householdId,
        Domain.CookbookSharing.CookbookShare share,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                db.CookbookShares.Add(
                    new CookbookShare
                    {
                        HouseholdId = householdId,
                        Id = share.Id,
                        CookbookId = share.CookbookId,
                        TokenHash = tokenHash,
                        CreatedBy = share.CreatedBy,
                        Role = share.Role,
                        CreatedAt = share.CreatedAt,
                        ExpiresAt = share.ExpiresAt,
                    }
                );
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<Domain.CookbookSharing.CookbookShare>> ListAsync(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .CookbookShares.AsNoTracking()
                            .Where(s =>
                                s.HouseholdId == householdId
                                && s.CookbookId == cookbookId
                                && (s.SharedWithHouseholdId != null || s.ExpiresAt > now)
                            )
                            .OrderBy(s => s.CreatedAt)
                            .ThenBy(s => s.Id)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(s => new Domain.CookbookSharing.CookbookShare(
                s.Id,
                s.CookbookId,
                s.CreatedBy,
                s.CreatedAt,
                s.ExpiresAt,
                s.Role,
                s.SharedWithHouseholdId,
                s.AcceptedAt
            )),
        ];

    public async Task<bool> EndAsync(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .CookbookShares.Where(s =>
                        s.HouseholdId == householdId
                        && s.CookbookId == cookbookId
                        && s.Id == shareId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public async Task<bool> SetRoleAsync(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CookbookShareRole role,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .CookbookShares.Where(s =>
                        s.HouseholdId == householdId
                        && s.CookbookId == cookbookId
                        && s.Id == shareId
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(s => s.Role, role),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<CookbookShareAcceptance?> AcceptAsync(
        Guid householdId,
        Guid accountId,
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        // A link this household has used still matches, so asking again after a lost answer succeeds.
        var found = await db
            .CookbookShares.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                s.TokenHash == tokenHash
                && (
                    (s.SharedWithHouseholdId == null && s.ExpiresAt > now)
                    || (s.SharedWithHouseholdId == householdId && s.ExpiresAt == null)
                )
                && !db
                    .Households.IgnoreQueryFilters()
                    .Any(h => h.Id == s.HouseholdId && h.SuspendedAt != null)
            )
            .Select(s => new
            {
                s.HouseholdId,
                s.Id,
                s.CookbookId,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (found is null)
            return null;
        if (found.HouseholdId == householdId)
            return new CookbookShareAcceptance(
                found.HouseholdId,
                found.CookbookId,
                CookbookShareOutcome.YourOwn
            );

        return await db.RunInHouseholdTransactionAsync<CookbookShareAcceptance?>(
            found.HouseholdId,
            async () =>
            {
                // Two links of one cookbook taken by one household at once take turns here, so the unique index never fires.
                var key = $"cookbook-share:{found.CookbookId}:{householdId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );

                if (
                    await db.CookbookShares.AnyAsync(
                        s =>
                            s.HouseholdId == found.HouseholdId
                            && s.CookbookId == found.CookbookId
                            && s.SharedWithHouseholdId == householdId,
                        cancellationToken
                    )
                )
                    return new CookbookShareAcceptance(
                        found.HouseholdId,
                        found.CookbookId,
                        CookbookShareOutcome.AlreadyShared
                    );

                // The row lock makes a second simultaneous accept of this link wait, then match nothing.
                var used = await db
                    .CookbookShares.Where(s =>
                        s.HouseholdId == found.HouseholdId
                        && s.Id == found.Id
                        && s.SharedWithHouseholdId == null
                        && s.ExpiresAt > now
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(s => s.SharedWithHouseholdId, householdId)
                                .SetProperty(s => s.AcceptedBy, accountId)
                                .SetProperty(s => s.AcceptedAt, now)
                                .SetProperty(s => s.ExpiresAt, (DateTimeOffset?)null),
                        cancellationToken
                    );
                return used == 0
                    ? null
                    : new CookbookShareAcceptance(
                        found.HouseholdId,
                        found.CookbookId,
                        CookbookShareOutcome.Added
                    );
            },
            cancellationToken
        );
    }

    public Task<CookbookShareAccess?> FindAccessAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        SelectSharesReadBy(householdId)
            .Where(s => s.CookbookId == cookbookId)
            .Select(s => new CookbookShareAccess(s.HouseholdId, s.CookbookId, s.Role, s.AcceptedAt))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CookbookShareAccess>> ListReadableAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await SelectSharesReadBy(householdId)
            .OrderBy(s => s.CookbookId)
            .Select(s => new CookbookShareAccess(s.HouseholdId, s.CookbookId, s.Role, s.AcceptedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListAcceptedCookbookIdsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync<IReadOnlyList<Guid>>(
            householdId,
            async () =>
                await db
                    .CookbookShares.AsNoTracking()
                    .Where(s => s.HouseholdId == householdId && s.SharedWithHouseholdId != null)
                    .Select(s => s.CookbookId)
                    .Distinct()
                    .OrderBy(id => id)
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task<IReadOnlyList<CookbookShareReader>> ListAcceptedReadersAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync<IReadOnlyList<CookbookShareReader>>(
            householdId,
            async () =>
                await db
                    .CookbookShares.AsNoTracking()
                    .Where(s => s.HouseholdId == householdId && s.SharedWithHouseholdId != null)
                    .Select(s => new CookbookShareReader(
                        s.CookbookId,
                        s.SharedWithHouseholdId!.Value
                    ))
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task<bool> LeaveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        await FindAccessAsync(householdId, cookbookId, cancellationToken) is { } access
        && await db.RunInHouseholdAsync(
            access.OwnerHouseholdId,
            () =>
                db
                    .CookbookShares.Where(s =>
                        s.HouseholdId == access.OwnerHouseholdId
                        && s.CookbookId == cookbookId
                        && s.SharedWithHouseholdId == householdId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    /// <summary>The shares another household gave this one to read.</summary>
    private IQueryable<CookbookShare> SelectSharesReadBy(Guid readingHouseholdId) =>
        db
            .CookbookShares.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                s.SharedWithHouseholdId == readingHouseholdId
                && !db
                    .Households.IgnoreQueryFilters()
                    .Any(h => h.Id == s.HouseholdId && h.SuspendedAt != null)
            );
}
