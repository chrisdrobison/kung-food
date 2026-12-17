namespace KungFood.Domain.PublicCookbooks;

/// <summary>Which household's cookbook a public link opens.</summary>
public sealed record PublicCookbookAccess(Guid HouseholdId, Guid CookbookId);
