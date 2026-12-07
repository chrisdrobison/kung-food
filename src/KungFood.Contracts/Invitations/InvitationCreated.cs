namespace KungFood.Contracts;

/// <summary>A new invitation. The token is shown here once and cannot be read again.</summary>
/// <param name="Id">The invitation's id, used to revoke it.</param>
/// <param name="Token">The secret to share, 43 URL-safe characters. Whoever holds it can join until it expires or is used.</param>
/// <param name="ExpiresAt">When it stops working, seven days after it was made.</param>
public sealed record InvitationCreated(Guid Id, string Token, DateTimeOffset ExpiresAt);
