using KungFood.Domain.Households;

namespace KungFood.Application.AccessTokens;

/// <summary>Makes an access token for the caller in their household. The answer carries the secret, once.</summary>
public sealed record MakeAccessToken(Caller Caller, string? Name) : IHouseholdScoped;
