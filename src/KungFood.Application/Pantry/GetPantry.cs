using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Reads the caller's household's pantry: its locations with the stock in each.</summary>
public sealed record GetPantry(Caller Caller) : IHouseholdScoped;
