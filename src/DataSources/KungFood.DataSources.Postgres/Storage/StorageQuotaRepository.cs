using KungFood.DataSources.Postgres.Admin;
using KungFood.Domain.Admin;
using KungFood.Domain.Storage;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Storage;

internal sealed class StorageQuotaRepository(KungFoodDbContext db) : IStorageQuotaRepository
{
    public async Task<StoredStorageQuotas> ForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        new(
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Households.AsNoTracking()
                        .Where(h => h.Id == householdId)
                        .Select(h => h.StorageQuotaMb)
                        .FirstOrDefaultAsync(cancellationToken),
                cancellationToken
            ),
            await SavedDefaultAsync(cancellationToken)
        );

    public Task<int?> SavedDefaultAsync(CancellationToken cancellationToken = default) =>
        db
            .ServerSettings.AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.HouseholdStorageQuotaMb)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<AdminChange> SetDefaultAsync(
        Guid adminId,
        int megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                await LockAsync(cancellationToken);
                var row = await db.ServerSettings.FirstOrDefaultAsync(
                    s => s.Id == 1,
                    cancellationToken
                );
                if (row?.HouseholdStorageQuotaMb == megabytes)
                    return AdminChange.Unchanged;

                if (row is null)
                    db.ServerSettings.Add(
                        new ServerSettings { HouseholdStorageQuotaMb = megabytes }
                    );
                else
                    row.HouseholdStorageQuotaMb = megabytes;

                await RecordAsync(
                    adminId,
                    AdminActionNames.StorageQuotaDefaultSet,
                    AdminActionNames.Server,
                    Guid.Empty,
                    "Storage quota",
                    Words(megabytes),
                    at,
                    cancellationToken
                );
                return AdminChange.Changed;
            },
            cancellationToken
        );

    public Task<AdminChange> SetHouseholdAsync(
        Guid adminId,
        Guid householdId,
        int? megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await LockAsync(cancellationToken);
                var household = await db.Households.FirstOrDefaultAsync(
                    h => h.Id == householdId,
                    cancellationToken
                );
                if (household is null)
                    return AdminChange.NoSuchHousehold;
                if (household.StorageQuotaMb == megabytes)
                    return AdminChange.Unchanged;

                household.StorageQuotaMb = megabytes;
                await RecordAsync(
                    adminId,
                    megabytes is null
                        ? AdminActionNames.HouseholdStorageQuotaCleared
                        : AdminActionNames.HouseholdStorageQuotaSet,
                    AdminActionNames.Household,
                    household.Id,
                    household.Name,
                    megabytes is { } mb ? Words(mb) : null,
                    at,
                    cancellationToken
                );
                return AdminChange.Changed;
            },
            cancellationToken
        );

    // Held until the transaction ends, so two admins saving at once change and record once each.
    private Task LockAsync(CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({ServerSettingsRepository.Lock})",
            cancellationToken
        );

    private async Task RecordAsync(
        Guid adminId,
        string action,
        string targetKind,
        Guid targetId,
        string targetName,
        string? details,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        db.AdminActions.Add(
            new AdminAction
            {
                Id = Guid.NewGuid(),
                AdminAccountId = adminId,
                AdminEmail = await db
                    .Accounts.AsNoTracking()
                    .Where(a => a.Id == adminId)
                    .Select(a => a.Email)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? "",
                Action = action,
                TargetKind = targetKind,
                TargetId = targetId,
                TargetName = targetName,
                Details = details,
                At = at,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Words(int megabytes) => megabytes == 0 ? "No limit" : $"{megabytes} MB";
}
