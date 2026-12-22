namespace KungFood.Contracts;

/// <summary>What one measure of a food weighs in the household's kitchen.</summary>
/// <param name="Measure">A volume (`cup`, `tbsp`, `tsp`, `floz`), a size (`small`, `medium`, `large`, `extra-large`) or a piece (`clove`, `slice`, `each` and the rest of the portion measures).</param>
/// <param name="Preparation">How the food is prepared (`chopped`, `sifted`), or null for none.</param>
/// <param name="Grams">The grams for one of the measure, a plain decimal with at most one decimal place such as `120` or `7.5`. A volume weight is 0.1 to 2.0 g per mL; a count weight is above 0 and at most 5000 g.</param>
public sealed record HouseholdFoodWeightChanges(string Measure, string? Preparation, string Grams);
