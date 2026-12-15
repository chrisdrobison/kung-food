namespace KungFood.Application.OAuth;

/// <summary>What the member is asked to allow: who asks, where the answer goes, what was asked for and the households to choose from.</summary>
public sealed record GetOAuthConsent(
    Guid AccountId,
    string ClientId,
    string RedirectUri,
    string? Scope
);
