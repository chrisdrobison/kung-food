namespace KungFood.Application.Admin;

/// <summary>Disables an account: ends its sessions and refuses its sign-in, tokens and connections.</summary>
/// <param name="AccountId">The account to disable.</param>
public sealed record DisableAccount(Guid AdminId, Guid AccountId);
