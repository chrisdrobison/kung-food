namespace KungFood.Domain.Admin;

/// <summary>A household in the admin Households list: its size and what it spent, never what is in it.</summary>
/// <param name="OwnerEmails">The emails of its owners, in alphabetical order.</param>
/// <param name="SpentUsd">What its model calls came to this calendar month (UTC).</param>
/// <param name="BudgetUsd">The budget it has: its own, else the server's default.</param>
/// <param name="HasOwnBudget">Whether <paramref name="BudgetUsd"/> is its own.</param>
/// <param name="CreatedAt">Null for a household made before the time was kept.</param>
/// <param name="Suspended">Whether an instance admin has suspended it.</param>
/// <param name="Deleting">Whether it is being deleted: it is suspended and cannot be resumed.</param>
/// <param name="StorageUsedBytes">What its stored photos, files and archives take, exactly.</param>
/// <param name="StorageQuotaBytes">The storage quota it has: its own, else the server's default; null is no limit.</param>
/// <param name="HasOwnStorageQuota">Whether <paramref name="StorageQuotaBytes"/> is its own.</param>
/// <param name="DefaultBudgetUsd">The server's default budget.</param>
/// <param name="DefaultStorageQuotaBytes">The server's default storage quota; null is no limit.</param>
public sealed record AdminHousehold(
    Guid Id,
    string Name,
    IReadOnlyList<string> OwnerEmails,
    int MemberCount,
    int EaterCount,
    int RecipeCount,
    int RecipePhotoCount,
    decimal SpentUsd,
    decimal BudgetUsd,
    bool HasOwnBudget,
    DateTimeOffset? CreatedAt,
    bool Suspended,
    bool Deleting,
    long StorageUsedBytes,
    long? StorageQuotaBytes,
    bool HasOwnStorageQuota,
    decimal DefaultBudgetUsd,
    long? DefaultStorageQuotaBytes
)
{
    /// <summary>Judges the month's spend against the budget.</summary>
    public LimitUse BudgetUse => LimitUseRules.JudgeUse(SpentUsd, BudgetUsd);

    /// <summary>Judges the stored bytes against the quota.</summary>
    public LimitUse StorageUse => LimitUseRules.JudgeUse(StorageUsedBytes, StorageQuotaBytes);
}
