using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Reads the recipes of the caller's household that use one stock of its pantry. Changes nothing.</summary>
public sealed record ListRecipesUsingPantryStock(Caller Caller, Guid StockId) : IHouseholdScoped;
