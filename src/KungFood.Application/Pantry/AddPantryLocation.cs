using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Adds a location, last in the household's order.</summary>
public sealed record AddPantryLocation(Caller Caller, string? Name) : IHouseholdScoped;
