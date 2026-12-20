namespace KungFood.Domain.Admin;

/// <summary>A household in the admin Households list: its size and what it spent, never what is in it.</summary>
/// <param name="OwnerEmails">The emails of its owners, in alphabetical order.</param>
/// <param name="SpentUsd">What its model calls came to this calendar month (UTC).</param>
/// <param name="BudgetUsd">The budget it has: its own, else the server's default.</param>
/// <param name="HasOwnBudget">Whether <paramref name="BudgetUsd"/> is its own.</param>
/// <param name="CreatedAt">Null for a household made before the time was kept.</param>
/// <param name="Suspended">Whether an instance admin has suspended it.</param>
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
    bool Suspended
);
