namespace KungFood.Domain.CookbookSharing;

/// <summary>Which household has a cookbook that another household reads, and what the reader may do with it.</summary>
public sealed record CookbookShareAccess(
    Guid OwnerHouseholdId,
    Guid CookbookId,
    CookbookShareRole Role
);
