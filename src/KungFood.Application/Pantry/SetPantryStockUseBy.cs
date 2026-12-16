using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Sets the day a stock should be used by, or clears it when no day is given.</summary>
public sealed record SetPantryStockUseBy(Caller Caller, Guid StockId, DateOnly? UseBy)
    : IHouseholdScoped;
