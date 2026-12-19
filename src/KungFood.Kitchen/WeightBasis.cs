namespace KungFood.Kitchen;

/// <summary>The portion a weight was worked out from, for one of its measure: a USDA half cup chopped at 80 g is a cup, chopped, at 160 g.</summary>
public sealed record WeightBasis(string Measure, string? Preparation, Rational Grams);
