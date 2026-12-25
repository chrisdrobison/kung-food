namespace KungFood.Contracts;

/// <summary>A household the admin Overview says to look at: it is at or near a limit, or suspended.</summary>
/// <param name="Id">The household's id.</param>
/// <param name="Name">The household's name.</param>
/// <param name="Suspended">Whether an instance admin has suspended it.</param>
/// <param name="SpentUsd">What its model calls came to this calendar month (UTC), in US dollars.</param>
/// <param name="BudgetUsd">The monthly model budget it has: its own, else the server's default.</param>
/// <param name="BudgetUse">How full that budget is.</param>
/// <param name="StorageUsedBytes">What its photos, files and archives take, exactly, in bytes.</param>
/// <param name="StorageQuotaBytes">The storage quota it has: its own, else the server's default; null is no limit.</param>
/// <param name="StorageUse">How full that quota is.</param>
public sealed record AdminHouseholdToCheck(
    Guid Id,
    string Name,
    bool Suspended,
    decimal SpentUsd,
    decimal BudgetUsd,
    LimitUse BudgetUse,
    long StorageUsedBytes,
    long? StorageQuotaBytes,
    LimitUse StorageUse
);
