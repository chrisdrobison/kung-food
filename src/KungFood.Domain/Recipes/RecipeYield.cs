using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What a recipe makes. <paramref name="Amount"/> is exact; <paramref name="AmountTo"/> is the high end of "4 to 6".
/// <paramref name="Unit"/> is what is counted, in words ("servings", "cookies", "9-inch pie"). A yield with no amount is words only and cannot drive scaling.
/// </summary>
public sealed record RecipeYield(Rational? Amount, Rational? AmountTo, string? Unit);
