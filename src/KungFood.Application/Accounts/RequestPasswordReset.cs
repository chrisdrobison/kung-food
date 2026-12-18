namespace KungFood.Application.Accounts;

/// <summary>Emails the account that uses this address a link to set a new password. Answers the same whether or not an account does.</summary>
/// <param name="PageAddress">The address of the reset page, without the token. The handler adds <c>#</c> and the token.</param>
public sealed record RequestPasswordReset(string Email, string PageAddress);
