namespace KungFood.Domain.Admin;

/// <summary>What a household has used against the budget and storage quota it has, never what is in it.</summary>
/// <param name="SpentUsd">What its model calls came to this calendar month (UTC).</param>
/// <param name="BudgetUsd">The budget it has: its own, else the server's default.</param>
/// <param name="StorageQuotaBytes">The storage quota it has: its own, else the server's default; null is no limit.</param>
public sealed record HouseholdUse(
    Guid Id,
    string Name,
    bool Suspended,
    decimal SpentUsd,
    decimal BudgetUsd,
    long StorageUsedBytes,
    long? StorageQuotaBytes
)
{
    /// <summary>Judges the month's spend against the budget.</summary>
    public LimitUse BudgetUse => LimitUseRules.JudgeUse(SpentUsd, BudgetUsd);

    /// <summary>Judges the stored bytes against the quota.</summary>
    public LimitUse StorageUse => LimitUseRules.JudgeUse(StorageUsedBytes, StorageQuotaBytes);
}
