namespace KungFood.Application.Admin;

/// <summary>Takes instance admin from the account. Answers <c>Result</c>: <c>SignInAgain</c> when the sign-in is not recent, <c>NoSuchAccount</c> when there is no such account, <c>LastAdmin</c> when it is the only admin. An account that is not an admin changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin revoking it, who may be the account itself.</param>
/// <param name="AccountId">The account to take admin from.</param>
/// <param name="SignedInAt">When the session of <paramref name="AdminId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record RevokeAdmin(Guid AdminId, Guid AccountId, DateTimeOffset? SignedInAt);
