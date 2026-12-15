using KungFood.Domain.AccessTokens;

namespace KungFood.Application.OAuth;

/// <summary>The member's answer to a consent: allow in one household with the permissions chosen, or deny.</summary>
public sealed record DecideOAuthConsent(
    Guid AccountId,
    string ClientId,
    string RedirectUri,
    string? Scope,
    bool Allow,
    Guid? HouseholdId,
    AccessTokenPermissions Permissions
);
