namespace KungFood.Domain.AccessTokens;

/// <summary>An access token a member made so an assistant can act as them. The secret is never part of it.</summary>
/// <param name="LastUsedAt">When it was last used, to within a minute; null until its first use.</param>
/// <param name="Permissions">What it may do, fixed when it is made.</param>
/// <param name="ExpiresAt">When it stops working; null for never.</param>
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
