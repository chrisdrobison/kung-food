using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One stock a cooked recipe may have used, with what is proposed for it.</summary>
/// <param name="StockId">The stock's id.</param>
/// <param name="Name">The food's name in the catalogue.</param>
/// <param name="LocationName">The name of the location the stock is in.</param>
/// <param name="Before">What the stock holds now.</param>
/// <param name="After">What is proposed.</param>
/// <param name="Estimate">True when `used` rests on what the food weighs rather than on a stated amount.</param>
/// <param name="Used">What the recipe took, in the stock's own unit, left out when it could not be worked out. Only shown, so a fraction too large for an amount is rounded to a thousandth.</param>
public sealed record PantryUseRowDetail(
    Guid StockId,
    string Name,
    string LocationName,
    PantryStockValuesDetail Before,
    PantryStockValuesDetail After,
    bool Estimate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        PantryAmount? Used = null
);
