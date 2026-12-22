using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;

namespace KungFood.Application.AccessTokens;

/// <summary>Makes an access token for the caller in their household, read only unless given more, working for the lifetime given. The answer carries the secret, once.</summary>
public sealed record CreateAccessToken(
    Caller Caller,
    string? Name,
    AccessTokenPermissions Permissions = AccessTokenPermissions.ReadOnly,
    AccessTokenLifetime Lifetime = AccessTokenRules.DefaultLifetime
) : IHouseholdScoped;
