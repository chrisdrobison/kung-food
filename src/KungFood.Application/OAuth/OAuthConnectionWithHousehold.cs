using KungFood.Domain.OAuth;

namespace KungFood.Application.OAuth;

/// <summary>A connection and the name of its household, which is null when the member no longer belongs to it.</summary>
public sealed record OAuthConnectionWithHousehold(
    OAuthConnection Connection,
    string? HouseholdName
);
