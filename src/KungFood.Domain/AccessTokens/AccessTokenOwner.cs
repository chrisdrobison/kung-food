namespace KungFood.Domain.AccessTokens;

/// <summary>Whose token a secret hash names, what it may do and what it is called: all a lookup by hash gives back.</summary>
public sealed record AccessTokenOwner(
    Guid Id,
    Guid AccountId,
    Guid HouseholdId,
    AccessTokenPermissions Permissions = AccessTokenPermissions.ReadOnly,
    string Name = ""
);
