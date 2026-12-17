namespace KungFood.Domain.CookbookSharing;

/// <summary>A share as the household that has the cookbook sees it: the household that reads it, or a link not yet used.</summary>
public sealed record CookbookShareListing(
    Guid Id,
    DateTimeOffset CreatedAt,
    string? HouseholdName,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? ExpiresAt
);
