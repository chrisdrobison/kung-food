namespace KungFood.Kitchen;

/// <summary>Merges household weights into USDA portions, replacing those of the same measure kind and preparation (ADR 0130).</summary>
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
