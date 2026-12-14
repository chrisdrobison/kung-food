namespace KungFood.Domain.AccessTokens;

/// <summary>Whose token a secret hash names, what it may do, what it is called and when it expires: all a lookup by hash gives back.</summary>
public sealed record AccessTokenOwner(
    Guid Id,
    Guid AccountId,
    Guid HouseholdId,
    AccessTokenPermissions Permissions = AccessTokenPermissions.ReadOnly,
    string Name = "",
    DateTimeOffset? ExpiresAt = null
);
