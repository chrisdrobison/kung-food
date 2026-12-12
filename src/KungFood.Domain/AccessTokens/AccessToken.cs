namespace KungFood.Domain.AccessTokens;

/// <summary>
/// An access token a member made so an assistant can read the household's data as them. The secret is never part of it; only a hash is kept.
/// <paramref name="LastUsedAt"/> is null until it is first used, and is kept to within a minute.
/// </summary>
public sealed record AccessToken(
    Guid Id,
    Guid AccountId,
    Guid HouseholdId,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt
);
