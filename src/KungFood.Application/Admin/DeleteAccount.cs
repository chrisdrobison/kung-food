namespace KungFood.Application.Admin;

/// <summary>Deletes an account, by the person or by an instance admin. Answers <c>Result</c>, checking in order and writing nothing until all hold: <c>SignInAgain</c> when the sign-in is not recent, <c>NoSuchAccount</c>, <c>AccountEmailMismatch</c> unless <paramref name="Email"/> is the account's email (trimmed, ignoring case), <c>LastAdmin</c> when the account is the only enabled admin. Then, in one transaction, each household the account is the only member of is marked suspended and deleting and sent as <see cref="DeleteHouseholdData"/>, an only owner with other members is replaced by the member who joined earliest, the OAuth grants and tokens of the account end, the account is deleted with what cascades from it, and <c>account-deleted</c> is recorded.</summary>
/// <param name="ActorId">The account asking: the person themself or an instance admin who has already passed the policy.</param>
/// <param name="AccountId">The account to delete.</param>
/// <param name="Email">The email the person typed to confirm.</param>
/// <param name="SignedInAt">When the session of <paramref name="ActorId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteAccount(
    Guid ActorId,
    Guid AccountId,
    string Email,
    DateTimeOffset? SignedInAt
);
