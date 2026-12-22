using KungFood.Domain.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.Storage;

/// <summary>A household's storage quota: its own, else the saved server default, else the configured one.</summary>
public sealed class StorageQuotas(
    IStorageQuotaRepository stored,
    IStoredBlobRepository ledger,
    StorageQuota configured
)
{
    public async Task<StorageQuota> GetHouseholdQuotaAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var saved = await stored.ForHouseholdAsync(householdId, cancellationToken);
        return (saved.Own ?? saved.Default) is { } mb ? StorageQuota.FromSaved(mb) : configured;
    }

    public async Task<StorageQuota> GetDefaultQuotaAsync(
        CancellationToken cancellationToken = default
    ) =>
        await stored.SavedDefaultAsync(cancellationToken) is { } mb
            ? StorageQuota.FromSaved(mb)
            : configured;

    /// <summary>True when the household has used all of its quota, so a single upload is refused.</summary>
    public async Task<bool> IsReachedAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var quota = await GetHouseholdQuotaAsync(householdId, cancellationToken);
        return quota.LimitBytes is not null
            && quota.IsReached(await ledger.TotalBytesAsync(householdId, cancellationToken));
    }

    /// <summary>True when an archive of this size is no larger than what is left of the household's quota.</summary>
    public async Task<bool> FitsAsync(
        Guid householdId,
        long archiveBytes,
        CancellationToken cancellationToken = default
    )
    {
        var quota = await GetHouseholdQuotaAsync(householdId, cancellationToken);
        return quota.LimitBytes is null
            || quota.Fits(
                await ledger.TotalBytesAsync(householdId, cancellationToken),
                archiveBytes
            );
    }
}
