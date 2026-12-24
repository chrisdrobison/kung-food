namespace KungFood.Domain.CookbookSharing;

/// <summary>A household that has accepted one of another household's cookbooks.</summary>
public sealed record CookbookShareReader(Guid CookbookId, Guid HouseholdId);
