namespace KungFood.FoodWeights;

/// <summary>
/// One portion a USDA <c>modifier</c> says with certainty. <paramref name="FromAlternatives"/> is true when the modifier named two
/// preparations ("chopped or diced") and this is one of them; <paramref name="HasDetail"/> when it carried a dimension in parentheses.
/// </summary>
public sealed record ModifierPortion(
    string Measure,
    string? Preparation,
    bool FromAlternatives,
    bool HasDetail
);
