namespace KungFood.Application.Admin;

/// <summary>Enables a disabled account: it signs in again and its access tokens and OAuth connections work again. Answers <c>Result</c>: <c>NoSuchAccount</c> for an unknown id. An account already enabled changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin enabling it.</param>
/// <param name="AccountId">The account to enable.</param>
public sealed record EnableAccount(Guid AdminId, Guid AccountId);
