namespace KungFood.Contracts;

/// <summary>A household in the admin Households list: its size and what it spent, never what is in it.</summary>
/// <param name="Id">The household's id.</param>
/// <param name="Name">The household's name.</param>
/// <param name="OwnerEmails">The emails of its owners.</param>
/// <param name="MemberCount">How many accounts belong to it.</param>
/// <param name="EaterCount">How many eaters it has.</param>
/// <param name="RecipeCount">How many recipes it has.</param>
/// <param name="RecipePhotoCount">How many recipe photos it has.</param>
/// <param name="SpentUsd">What its model calls came to this calendar month (UTC), in US dollars.</param>
/// <param name="BudgetUsd">The monthly model budget it has: its own, else the server's default.</param>
/// <param name="HasOwnBudget">Whether <c>budgetUsd</c> is its own.</param>
/// <param name="CreatedAt">When it was made; null when that was not kept, for a household made before it was.</param>
/// <param name="Suspended">Whether an instance admin has suspended it: its members cannot open it.</param>
/// <param name="Deleting">Whether it is being deleted: it is suspended and cannot be resumed.</param>
/// <param name="StorageUsedBytes">What its photos, files and archives take, exactly, in bytes.</param>
/// <param name="StorageQuotaBytes">The storage quota it has: its own, else the server's default; null is no limit.</param>
/// <param name="HasOwnStorageQuota">Whether <c>storageQuotaBytes</c> is its own.</param>
/// <param name="BudgetUse">How full the budget is with this month's spend.</param>
/// <param name="StorageUse">How full the storage quota is.</param>
/// <param name="DefaultBudgetUsd">The server's default monthly model budget.</param>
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
    LimitUse BudgetUse,
    LimitUse StorageUse,
    decimal DefaultBudgetUsd,
    long? DefaultStorageQuotaBytes
);
