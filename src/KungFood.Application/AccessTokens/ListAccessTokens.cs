using KungFood.Domain.Households;

namespace KungFood.Application.AccessTokens;

/// <summary>Lists the access tokens the caller made in their household, newest first. The answer never holds a secret.</summary>
public sealed record ListAccessTokens(Caller Caller) : IHouseholdScoped;
