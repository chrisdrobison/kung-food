using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Turns an own item into a catalogue food, keeping its state, amount and use-by day.</summary>
public sealed record LinkPantryStock(Caller Caller, Guid StockId, string? FoodId)
    : IHouseholdScoped;
