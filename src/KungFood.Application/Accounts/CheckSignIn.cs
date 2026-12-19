namespace KungFood.Application.Accounts;

/// <summary>Asks whether the account may sign in, and whether a session it already has may go on. Answers <c>Result</c>: <c>NoSuchAccount</c> for an unknown id, <c>AccountDisabled</c> when an admin has disabled it.</summary>
/// <param name="AccountId">The account.</param>
public sealed record CheckSignIn(Guid AccountId);
