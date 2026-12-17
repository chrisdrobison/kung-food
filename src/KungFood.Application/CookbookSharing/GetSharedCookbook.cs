using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>Reads a cookbook another household shares with the caller's, with its recipes as they are now, in the cookbook's order.</summary>
public sealed record GetSharedCookbook(Caller Caller, Guid CookbookId) : IHouseholdScoped;
