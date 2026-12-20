namespace KungFood.Kitchen;

/// <summary>
/// The exact amount of one nutrient. <paramref name="Partial"/> is true when a counted line's food has no value for it, so the amount is
/// at least what it says.
/// </summary>
public sealed record NutrientTotal(Nutrient Nutrient, Rational Amount, bool Partial);
