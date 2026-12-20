namespace KungFood.Kitchen;

/// <summary>A counted ingredient line: what it weighs and what 100 g of its food holds.</summary>
public sealed record NutritionLine(Rational Grams, FoodNutrients Per100Grams);
