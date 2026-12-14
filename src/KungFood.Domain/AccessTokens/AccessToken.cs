namespace KungFood.Domain.AccessTokens;

/// <summary>
/// An access token a member made so an assistant can read the household's data as them. The secret is never part of it; only a hash is kept.
/// <paramref name="LastUsedAt"/> is null until it is first used, and is kept to within a minute. <paramref name="Permissions"/> and <paramref name="ExpiresAt"/> are fixed when it is made;
/// it stops working at <paramref name="ExpiresAt"/>, and never when that is null.
/// </summary>
public sealed record AccessToken(
    Guid Id,
    Guid AccountId,
    Guid HouseholdId,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    AccessTokenPermissions Permissions = AccessTokenPermissions.ReadOnly,
    DateTimeOffset? ExpiresAt = null
);
