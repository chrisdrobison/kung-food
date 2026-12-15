namespace KungFood.Contracts;

/// <summary>A household the member may let a client act in.</summary>
/// <param name="Id">The household's id.</param>
/// <param name="Name">The household's name.</param>
public sealed record OAuthHouseholdOption(Guid Id, string Name);
