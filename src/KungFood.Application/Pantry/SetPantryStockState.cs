using KungFood.Domain.Households;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

public sealed record SetPantryStockState(Caller Caller, Guid StockId, StockState State)
    : IHouseholdScoped;
