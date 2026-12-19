namespace KungFood.Kitchen;

/// <summary>
/// Puts a household's own weights among a food's USDA portions ([ADR 0130](../../doc/decisions/0130-household-food-weights.md)). Pure.
/// A household volume weight replaces every USDA volume portion with the same preparation, whatever volume measure each has. A household
/// count weight replaces the USDA portion with the same measure and preparation. A weight with nothing to replace is added.
/// </summary>
public static class HouseholdPortions
{
    public static IReadOnlyList<WeightPortion> Merge(
        IReadOnlyList<WeightPortion> usda,
        IReadOnlyList<WeightPortion> household
    )
    {
        var merged = usda.ToList();
        foreach (var weight in household)
        {
            merged.RemoveAll(p => Replaces(weight, p));
            merged.Add(weight);
        }
        return merged;
    }

    private static bool Replaces(WeightPortion weight, WeightPortion portion) =>
        portion.Preparation == weight.Preparation
        && (
            PortionMeasures.IsVolume(weight.Measure)
                ? PortionMeasures.IsVolume(portion.Measure)
                : portion.Measure == weight.Measure
        );
}
