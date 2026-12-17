using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Sets the state, amount and use-by day of 1 to 100 stocks, each once, all or nothing, as one change.
/// </summary>
public sealed record SetPantryStocks(Caller Caller, IReadOnlyList<PantryStockSetting> Entries)
    : IHouseholdScoped;
