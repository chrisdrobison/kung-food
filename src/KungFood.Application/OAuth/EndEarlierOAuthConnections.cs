namespace KungFood.Application.OAuth;

/// <summary>Ends the consents the account gave the client in the household before the one just made, so the same pair is never connected twice.</summary>
public sealed record EndEarlierOAuthConnections(
    Guid AccountId,
    string ClientId,
    Guid HouseholdId,
    Guid KeepId
);
