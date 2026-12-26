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
        var sealedKey = sealer.Seal(
            key.Secret?.Value ?? "",
            householdId,
            key.Provider,
            key.Region,
            key.Address,
            key.Model
        );
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "HouseholdModelKeys" ("HouseholdId", "Provider", "Region", "Address", "Model", "SealedKey", "SavedAt")
                    VALUES ({householdId}, {provider}, {key.Region}, {key.Address}, {key.Model}, {sealedKey}, {at})
                    ON CONFLICT ("HouseholdId") DO UPDATE SET "Provider" = EXCLUDED."Provider", "Region" = EXCLUDED."Region",
                        "Address" = EXCLUDED."Address", "Model" = EXCLUDED."Model", "SealedKey" = EXCLUDED."SealedKey",
                        "SavedAt" = EXCLUDED."SavedAt"
                    """,
                    cancellationToken
                ),
            cancellationToken
        );
        return new SavedHouseholdModelKey(
            key.Provider,
            key.Region,
            key.Address,
            key.Model,
            key.Secret is not null,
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

        var provider = ParseProvider(row.Provider);
        var usable = provider is { } known ? OpenKey(row, known) : null;
        return new StoredHouseholdModelKey(
            new SavedHouseholdModelKey(
                provider,
                row.Region,
                row.Address,
                row.Model,
                ModelKeySealer.HoldsKey(row.SealedKey),
                row.SavedAt,
                NeedsSavingAgain: usable is null
            ),
            usable
        );
    }

    /// <summary>The provider with exactly this name, or null: a number or another spelling names none.</summary>
    private static HouseholdModelProvider? ParseProvider(string name) =>
        Enum.GetValues<HouseholdModelProvider>()
            .Cast<HouseholdModelProvider?>()
            .FirstOrDefault(p => p.ToString() == name);

    /// <summary>The whole key the row holds, or null when it does not open or is not one that may be kept.</summary>
    private Domain.Models.HouseholdModelKey? OpenKey(
        HouseholdModelKey row,
        HouseholdModelProvider provider
    )
    {
        if (row.SealedKey is not { } sealedKey)
            return null;
        var secret = sealer.TryOpen(
            sealedKey,
            row.HouseholdId,
            provider,
            row.Region,
            row.Address,
            row.Model
        );
        if (secret is null)
            return null;
        Domain.Models.HouseholdModelKey.TryMake(
            provider,
            new ModelKeySecret(secret),
            row.Region,
            row.Address,
            row.Model,
            out var made
        );
        return made;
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
