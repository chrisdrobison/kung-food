namespace KungFood.Domain.CookbookSharing;

/// <summary>
/// A cookbook offered to another household by a link, or already taken by one. The link's token is never part of it.
/// <paramref name="Role"/> is what the household that takes it may do. <paramref name="ExpiresAt"/> is set while the link is open and cleared once a household has taken it.
/// </summary>
public sealed record CookbookShare(
    Guid Id,
    Guid CookbookId,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    CookbookShareRole Role = CookbookShareRole.Viewer,
    Guid? SharedWithHouseholdId = null,
    DateTimeOffset? AcceptedAt = null
);
