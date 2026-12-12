using KungFood.Domain.Households;

namespace KungFood.Application.AccessTokens;

/// <summary>Revokes one of the caller's own access tokens, so the secret finds nothing at once.</summary>
public sealed record RevokeAccessToken(Caller Caller, Guid TokenId) : IHouseholdScoped;
