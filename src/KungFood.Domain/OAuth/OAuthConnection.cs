using KungFood.Domain.AccessTokens;

namespace KungFood.Domain.OAuth;

/// <summary>What a member allowed a client in one household: the newest consent of that client for that household.</summary>
public sealed record OAuthConnection(
    Guid Id,
    string ClientId,
    string ClientName,
    Guid HouseholdId,
    AccessTokenPermissions Permissions,
    DateTimeOffset CreatedAt
);
