using KungFood.Domain.Storage;

namespace KungFood.Domain.Admin;

/// <summary>A household's spend and stored bytes with its own limits, before the server's defaults are applied.</summary>
/// <param name="SpentUsd">What its model calls came to in the month asked for.</param>
/// <param name="OwnBudgetUsd">Its own monthly model budget; null when it has the server's default.</param>
/// <param name="OwnStorageQuotaMb">Its own quota as saved, 0 being no limit; null when it has the server's default.</param>
public sealed record HouseholdMonthUse(
    Guid Id,
    string Name,
    bool Suspended,
    decimal SpentUsd,
    decimal? OwnBudgetUsd,
    long StorageUsedBytes,
    int? OwnStorageQuotaMb
)
{
    /// <summary>Gives the household the server's defaults for the limits it has none of its own for.</summary>
    public HouseholdUse ApplyDefaults(decimal defaultBudgetUsd, StorageQuota defaultQuota) =>
        new(
            Id,
            Name,
            Suspended,
            SpentUsd,
            OwnBudgetUsd ?? defaultBudgetUsd,
            StorageUsedBytes,
            (OwnStorageQuotaMb is { } own ? StorageQuota.FromSaved(own) : defaultQuota).LimitBytes
        );
}
