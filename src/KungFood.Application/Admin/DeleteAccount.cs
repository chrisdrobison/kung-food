namespace KungFood.Application.Admin;

/// <summary>Deletes an account and each household it is the only member of.</summary>
/// <param name="ActorId">The account asking: the person themself or an instance admin who has already passed the policy.</param>
/// <param name="Email">The email the person typed to confirm.</param>
/// <param name="SignedInAt">When the session of <paramref name="ActorId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteAccount(
    Guid ActorId,
    Guid AccountId,
    string Email,
    DateTimeOffset? SignedInAt
);
