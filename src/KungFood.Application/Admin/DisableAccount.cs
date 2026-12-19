namespace KungFood.Application.Admin;

/// <summary>Disables an account: it cannot sign in, its open sessions end and its access tokens and OAuth connections are refused until it is enabled. Nothing is deleted. Answers <c>Result</c>: <c>NoSuchAccount</c> for an unknown id, <c>DisableOwnAccount</c> when the account is the admin's own, <c>LastAdmin</c> when it is the only enabled admin. An account already disabled changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin disabling it.</param>
/// <param name="AccountId">The account to disable.</param>
public sealed record DisableAccount(Guid AdminId, Guid AccountId);
