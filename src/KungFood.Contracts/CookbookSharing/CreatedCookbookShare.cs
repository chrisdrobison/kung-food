namespace KungFood.Contracts;

/// <summary>A new link to a cookbook. The token is shown here once and cannot be read again.</summary>
/// <param name="Id">The share's id, used to withdraw the link.</param>
/// <param name="Token">The secret to share, 43 URL-safe characters. Whoever holds it can add the cookbook to one household until it expires or is used.</param>
/// <param name="ExpiresAt">When it stops working, seven days after it was made.</param>
public sealed record CreatedCookbookShare(Guid Id, string Token, DateTimeOffset ExpiresAt);
