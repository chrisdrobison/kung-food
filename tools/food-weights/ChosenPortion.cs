namespace KungFood.FoodWeights;

/// <summary>A portion kept for a food: the measure, the preparation, and the amount and grams as exact decimal text.</summary>
public sealed record ChosenPortion(
    string Measure,
    string? Preparation,
    string Amount,
    string Grams
);
