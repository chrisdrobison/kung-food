using KungFood.Kitchen;

namespace KungFood.Domain.Foods;

/// <summary>The rules for a household's own weights of a food ([ADR 0130](../../../doc/decisions/0130-household-food-weights.md)).</summary>
public static class HouseholdFoodWeights
{
    /// <summary>The most a count measure may weigh, in grams.</summary>
    public const long CountGramsMax = 5000;

    /// <summary>A volume weight is a density: between 0.1 and 2.0 g per mL.</summary>
    public static readonly Rational DensityMin = new(1, 10);

    public static readonly Rational DensityMax = new(2);

    public static HouseholdWeightProblem? Check(string measure, string? preparation, Rational grams)
    {
        if (CheckNames(measure, preparation) is { } unknown)
            return unknown;

        var plausible = PortionMeasures.FindUnit(measure) is { } unit
            ? grams >= DensityMin * unit.ToBase && grams <= DensityMax * unit.ToBase
            : grams.Sign > 0 && grams <= CountGramsMax;
        return plausible ? null : HouseholdWeightProblem.OutOfRange;
    }

    public static HouseholdWeightProblem? CheckNames(string measure, string? preparation) =>
        !PortionMeasures.All.Contains(measure) ? HouseholdWeightProblem.MeasureUnknown
        : preparation is not null && !PortionPreparations.All.Contains(preparation)
            ? HouseholdWeightProblem.PreparationUnknown
        : null;

    /// <summary>The exact grams of a plain decimal with at most one decimal place, or null when the text is anything else.</summary>
    public static Rational? ParseGrams(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var point = text.IndexOf('.');
        if (point >= 0 && text.Length - point - 1 != 1)
            return null;
        try
        {
            return ExactDecimal.Parse(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
