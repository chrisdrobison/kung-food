using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

public sealed record RemovePantryStock(Caller Caller, Guid StockId) : IHouseholdScoped;
