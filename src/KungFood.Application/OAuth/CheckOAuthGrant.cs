namespace KungFood.Application.OAuth;

/// <summary>Whether the member still belongs to the household a grant was made in, asked before a token is given for it.</summary>
public sealed record CheckOAuthGrant(Guid AccountId, Guid HouseholdId);
