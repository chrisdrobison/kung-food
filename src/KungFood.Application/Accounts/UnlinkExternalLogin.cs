namespace KungFood.Application.Accounts;

/// <summary>Removes an external login from the account, unless it is the account's only way to sign in.</summary>
public sealed record UnlinkExternalLogin(Guid AccountId, string Provider, string Subject);
