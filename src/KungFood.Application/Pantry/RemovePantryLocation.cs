using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Removes a location and the stock in it.</summary>
public sealed record RemovePantryLocation(Caller Caller, Guid LocationId) : IHouseholdScoped;
