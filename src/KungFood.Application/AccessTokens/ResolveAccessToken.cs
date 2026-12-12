namespace KungFood.Application.AccessTokens;

/// <summary>Finds the member and household an access token acts for, if the token is live and the member is still in the household. A transport then sends <c>ResolveCaller</c> for the caller.</summary>
public sealed record ResolveAccessToken(string? Secret);
