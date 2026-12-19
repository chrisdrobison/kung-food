namespace KungFood.Contracts;

/// <summary>What an ingredient line's amount weighs, worked out from the weights of the line's known food: the household's own where it set one, otherwise USDA's averages.</summary>
/// <param name="Grams">The weight in grams, or the lower bound of a range, exact.</param>
/// <param name="GramsTo">The upper bound when the line's amount is a range, otherwise null.</param>
/// <param name="Source">Where the weight comes from: `usda`, USDA FoodData Central, or `household`, the household's own weight of the food.</param>
/// <param name="Estimate">True for `usda`: an average for the food, not a measurement of this one. False for `household`.</param>
/// <param name="Basis">The portion the weight came from, for one of its measure.</param>
public sealed record IngredientWeightDetail(
    Fraction Grams,
    Fraction? GramsTo,
    string Source,
    bool Estimate,
    WeightBasisDetail Basis
);
