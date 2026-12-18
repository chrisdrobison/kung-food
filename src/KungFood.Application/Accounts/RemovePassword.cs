namespace KungFood.Application.Accounts;

/// <summary>Removes the account's password, unless it is the account's only way to sign in.</summary>
public sealed record RemovePassword(Guid AccountId);
