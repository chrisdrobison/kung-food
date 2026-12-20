namespace KungFood.Contracts;

/// <summary>One nutrient of a recipe's nutrition.</summary>
/// <param name="Key">Which nutrient: `calories`, `fat`, `saturatedFat`, `carbohydrate`, `fiber`, `sugars`, `protein` or `sodium`. Calories are kcal, sodium is mg, the rest are g.</param>
/// <param name="Amount">The exact amount for one serving, or for the whole recipe when the basis is `recipe`.</param>
/// <param name="Shown">The amount rounded as a nutrition label rounds it: "240", "2.5".</param>
/// <param name="Partial">True when a counted ingredient's food has no USDA value for this nutrient, so the amount is at least what it says.</param>
public sealed record NutrientDetail(string Key, Fraction Amount, string Shown, bool Partial);
