using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A food of the catalogue an eater does not eat. It covers exactly that food, not foods made from it.</summary>
/// <param name="Food">The catalogue food's id, such as `peanut`, as the foods search gives it.</param>
/// <param name="Kind">Why. Required; a missing or unknown kind is refused as a malformed request.</param>
public sealed record EaterFoodRequest(
    string? Food,
    [property: JsonRequired] FoodExclusionKind Kind
);
