namespace KungFood.Domain.CookbookSharing;

/// <summary>
/// A cookbook offered to another household by a link, or already taken by one. The link's token is never part of it.
/// <paramref name="ExpiresAt"/> is set while the link is open and cleared once a household has taken it.
/// </summary>
public sealed record CookbookShare(
    Guid Id,
    Guid CookbookId,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    Guid? SharedWithHouseholdId = null,
    DateTimeOffset? AcceptedAt = null
);
