using KungFood.Domain.AccessTokens;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.AccessTokens;

internal sealed class AccessTokenRepository(KungFoodDbContext db) : IAccessTokenRepository
{
    public async Task<bool> AddAsync(
        Guid householdId,
        Domain.AccessTokens.AccessToken token,
        byte[] secretHash,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var key = $"access-tokens:{householdId}:{token.AccountId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                return await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "AccessTokens" ("Id", "HouseholdId", "AccountId", "Name", "SecretHash", "CreatedAt", "Permissions", "ExpiresAt")
                    SELECT {token.Id}, {householdId}, {token.AccountId}, {token.Name}, {secretHash}, {token.CreatedAt}, {(int)
                        token.Permissions}, {token.ExpiresAt}
                    WHERE (SELECT count(*) FROM "AccessTokens" WHERE "HouseholdId" = {householdId} AND "AccountId" = {token.AccountId}) < {limit}
                    """,
                    cancellationToken
                );
            },
            cancellationToken
        ) > 0;

    public Task<IReadOnlyList<Domain.AccessTokens.AccessToken>> ListAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync<IReadOnlyList<Domain.AccessTokens.AccessToken>>(
            householdId,
            async () =>
                await db
                    .AccessTokens.AsNoTracking()
                    .Where(t => t.HouseholdId == householdId && t.AccountId == accountId)
                    .OrderByDescending(t => t.CreatedAt)
                    .ThenByDescending(t => t.Id)
                    .Select(t => new Domain.AccessTokens.AccessToken(
                        t.Id,
                        t.AccountId,
                        t.HouseholdId,
                        t.Name,
                        t.CreatedAt,
                        t.LastUsedAt,
                        (AccessTokenPermissions)t.Permissions,
                        t.ExpiresAt
                    ))
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task<bool> RevokeAsync(
        Guid householdId,
        Guid accountId,
        Guid tokenId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .AccessTokens.Where(t =>
                        t.Id == tokenId && t.HouseholdId == householdId && t.AccountId == accountId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public Task<AccessTokenOwner?> FindOwnerBySecretHashAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    ) =>
        db
            .AccessTokens.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.SecretHash == secretHash)
            .Select(t => new AccessTokenOwner(
                t.Id,
                t.AccountId,
                t.HouseholdId,
                (AccessTokenPermissions)t.Permissions,
                t.Name,
                t.ExpiresAt
            ))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task RecordUseAsync(
        Guid householdId,
        Guid tokenId,
        DateTimeOffset now,
        TimeSpan interval,
        CancellationToken cancellationToken = default
    )
    {
        var before = now - interval;
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .AccessTokens.Where(t =>
                        t.Id == tokenId
                        && t.HouseholdId == householdId
                        && (t.LastUsedAt == null || t.LastUsedAt <= before)
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(t => t.LastUsedAt, now),
                        cancellationToken
                    ),
            cancellationToken
        );
    }
}
