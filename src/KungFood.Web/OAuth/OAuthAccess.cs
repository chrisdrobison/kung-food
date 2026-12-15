#pragma warning disable CS1591 // public only so a test can stand in for the reader; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>What an OAuth access token says about who is calling: the member, the household and permissions they allowed, the grant and the client.</summary>
public sealed record OAuthAccess(
    Guid AccountId,
    Guid HouseholdId,
    int Permissions,
    Guid AuthorizationId,
    string ClientHost
);
