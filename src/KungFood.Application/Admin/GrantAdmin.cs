namespace KungFood.Application.Admin;

/// <summary>Makes the account an instance admin. Answers <c>Result</c>: <c>SignInAgain</c> when the sign-in is not recent, <c>NoSuchAccount</c> when there is no such account. An account that already is an admin changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin granting it.</param>
/// <param name="AccountId">The account to make an admin.</param>
/// <param name="SignedInAt">When the session of <paramref name="AdminId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record GrantAdmin(Guid AdminId, Guid AccountId, DateTimeOffset? SignedInAt);
