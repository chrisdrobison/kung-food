using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What an item's contributions come to, exact. Nothing is rounded.</summary>
/// <param name="Parts">One part per dimension (mass, then volume, then count) for amounts that cannot be added or weighed, or a single part. Empty when no contribution has an amount.</param>
/// <param name="Estimate">True when the single part is a total in grams worked out from average weights: the browser marks it as an estimate.</param>
/// <param name="Source">Where the average weights come from: `usda`, USDA FoodData Central. Present only when `estimate` is true.</param>
public sealed record ShoppingAmountDetail(
    IReadOnlyList<ShoppingAmountPartDetail> Parts,
    bool Estimate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Source = null
);
