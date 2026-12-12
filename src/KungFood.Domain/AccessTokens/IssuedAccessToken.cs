namespace KungFood.Domain.AccessTokens;

/// <summary>A token just made, with its secret, which exists only here and is never read back.</summary>
public sealed record IssuedAccessToken(AccessToken Token, string Secret);
