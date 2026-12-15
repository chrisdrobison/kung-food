namespace KungFood.Application.OAuth;

/// <summary>Ends one of the account's own connections and every earlier consent of the same client in the same household; their tokens stop working at once.</summary>
public sealed record EndOAuthConnection(Guid AccountId, Guid ConnectionId);
