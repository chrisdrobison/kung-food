using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>
/// One stock a cooked recipe may have used: what it holds <paramref name="Before"/> and what is proposed <paramref name="After"/>.
/// <paramref name="Used"/> is what the recipe took in the stock's own unit, null when that could not be worked out;
/// <paramref name="Estimate"/> is true when it rests on weight portions.
/// </summary>
public sealed record PantryUseRow(
    Guid StockId,
    string FoodName,
    string LocationName,
    PantryStockValues Before,
    PantryStockValues After,
    Quantity? Used,
    bool Estimate
);
