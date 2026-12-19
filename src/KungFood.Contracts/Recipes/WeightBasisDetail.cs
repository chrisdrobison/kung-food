namespace KungFood.Contracts;

/// <summary>The portion a line's weight was worked out from, for one of its measure.</summary>
/// <param name="Measure">The portion's measure: `cup`, `large`, `clove`.</param>
/// <param name="Preparation">The portion's preparation, or null.</param>
/// <param name="Grams">What one of the measure weighs, exact. A USDA half cup chopped at 80 g is 160 g for one cup.</param>
public sealed record WeightBasisDetail(string Measure, string? Preparation, Fraction Grams);
