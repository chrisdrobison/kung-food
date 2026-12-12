namespace KungFood.Domain.AccessTokens;

/// <summary>Whose token a secret hash names: all a lookup by hash gives back.</summary>
public sealed record AccessTokenOwner(Guid Id, Guid AccountId, Guid HouseholdId);
