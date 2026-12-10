namespace KungFood.Contracts;

/// <summary>What an ingredient line's amount weighs, worked out from average weights of the line's known food.</summary>
/// <param name="Grams">The weight in grams, or the lower bound of a range, exact.</param>
/// <param name="GramsTo">The upper bound when the line's amount is a range, otherwise null.</param>
/// <param name="Source">Where the weights come from: `usda`, USDA FoodData Central.</param>
/// <param name="Estimate">True: an average for the food, not a measurement of this one.</param>
public sealed record IngredientWeightDetail(
    Fraction Grams,
    Fraction? GramsTo,
    string Source,
    bool Estimate
);
