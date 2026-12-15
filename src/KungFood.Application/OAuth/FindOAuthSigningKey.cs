namespace KungFood.Application.OAuth;

/// <summary>Asks for the signing key of the authorization server, as it is kept: sealed by the host, which is the only one that can open it.</summary>
public sealed record FindOAuthSigningKey;
