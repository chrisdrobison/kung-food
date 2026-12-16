using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

public sealed record MovePantryStock(Caller Caller, Guid StockId, Guid LocationId)
    : IHouseholdScoped;
