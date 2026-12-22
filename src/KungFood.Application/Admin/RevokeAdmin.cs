namespace KungFood.Application.Admin;

/// <summary>Takes instance admin from the account, unless it is the only admin.</summary>
/// <param name="AdminId">The admin revoking it, who may be the account itself.</param>
/// <param name="SignedInAt">When the session of <paramref name="AdminId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record RevokeAdmin(Guid AdminId, Guid AccountId, DateTimeOffset? SignedInAt);
