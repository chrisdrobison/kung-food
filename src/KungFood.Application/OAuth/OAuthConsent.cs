using KungFood.Domain.AccessTokens;

namespace KungFood.Application.OAuth;

/// <summary>The facts of one consent. The client's name is its own word for itself; the hosts are what the server worked out.</summary>
public sealed record OAuthConsent(
    string ClientHost,
    string ClientName,
    string RedirectHost,
    bool OnlyLoopbackRedirects,
    AccessTokenPermissions Requested,
    IReadOnlyList<OAuthHouseholdChoice> Households
);
