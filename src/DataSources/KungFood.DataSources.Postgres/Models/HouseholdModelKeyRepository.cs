using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Models;

internal sealed class HouseholdModelKeyRepository(KungFoodDbContext db, ModelKeySealer sealer)
    : IHouseholdModelKeyRepository
{
    public async Task<SavedHouseholdModelKey> SaveAsync(
        Guid householdId,
        Domain.Models.HouseholdModelKey key,
        DateTimeOffset savedAt,
        CancellationToken cancellationToken = default
    )
    {
        // Postgres keeps microseconds, so the answer says what a later read will.
        var at = new DateTimeOffset(savedAt.UtcTicks - savedAt.UtcTicks % 10, TimeSpan.Zero);
        var provider = key.Provider.ToString();
        var sealedKey = key.Secret is { } secret
            ? sealer.Seal(secret, householdId, key.Provider, key.Region, key.Address)
            : null;
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "HouseholdModelKeys" ("HouseholdId", "Provider", "Region", "Address", "SealedKey", "SavedAt")
                    VALUES ({householdId}, {provider}, {key.Region}, {key.Address}, {sealedKey}, {at})
                    ON CONFLICT ("HouseholdId") DO UPDATE SET "Provider" = EXCLUDED."Provider", "Region" = EXCLUDED."Region",
                        "Address" = EXCLUDED."Address", "SealedKey" = EXCLUDED."SealedKey", "SavedAt" = EXCLUDED."SavedAt"
                    """,
                    cancellationToken
                ),
            cancellationToken
        );
        return new SavedHouseholdModelKey(
            key.Provider,
            key.Region,
            key.Address,
            sealedKey is not null,
            at,
            NeedsSavingAgain: false
        );
    }

    public async Task<StoredHouseholdModelKey?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var row = await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .HouseholdModelKeys.AsNoTracking()
                    .FirstOrDefaultAsync(k => k.HouseholdId == householdId, cancellationToken),
            cancellationToken
        );
        if (row is null)
            return null;

        var secret = row.SealedKey is { } sealedKey
            ? sealer.TryOpen(sealedKey, householdId, row.Provider, row.Region, row.Address)
            : null;
        return new StoredHouseholdModelKey(
            new SavedHouseholdModelKey(
                row.Provider,
                row.Region,
                row.Address,
                row.SealedKey is not null,
                row.SavedAt,
                NeedsSavingAgain: row.SealedKey is not null && secret is null
            ),
            secret
        );
    }

    public Task RemoveAsync(Guid householdId, CancellationToken cancellationToken = default) =>
        db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .HouseholdModelKeys.Where(k => k.HouseholdId == householdId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        );
}
