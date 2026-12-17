namespace KungFood.Domain.CookbookSharing;

/// <summary>Which household has a cookbook that another household reads.</summary>
public sealed record CookbookShareAccess(Guid OwnerHouseholdId, Guid CookbookId);
