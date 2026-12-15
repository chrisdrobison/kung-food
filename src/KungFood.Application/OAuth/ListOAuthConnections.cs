namespace KungFood.Application.OAuth;

/// <summary>The account's own OAuth connections, newest first, in every household it allowed a client in.</summary>
public sealed record ListOAuthConnections(Guid AccountId);
