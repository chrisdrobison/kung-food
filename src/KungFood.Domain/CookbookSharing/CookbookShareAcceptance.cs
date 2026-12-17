namespace KungFood.Domain.CookbookSharing;

/// <summary>The cookbook a link was for, and what accepting it did.</summary>
public sealed record CookbookShareAcceptance(
    Guid OwnerHouseholdId,
    Guid CookbookId,
    CookbookShareOutcome Outcome
);
