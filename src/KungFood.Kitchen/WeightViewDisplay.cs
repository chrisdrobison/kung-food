namespace KungFood.Kitchen;

/// <summary>
/// Shows a line by weight, in grams or ounces and pounds. An estimate is marked unless it is the household's own; a volume under one US
/// tablespoon stays a volume.
/// </summary>
public static class WeightViewDisplay
{
    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale
    ) => Display(quantity, estimate, scale, UnitSystem.Metric);

    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale,
        UnitSystem units
    ) => Display(quantity, estimate, scale, units, DisplayTolerance.Default);

    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale,
        UnitSystem units,
        Rational tolerance
    ) => Display(quantity, estimate, scale, units, tolerance, ScaleMode.Linear);

    /// <summary>A count line with no weight to show is shown by its <paramref name="mode"/>. A fixed line is weighed as written; a to-taste one reads to taste.</summary>
    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale,
        UnitSystem units,
        Rational tolerance,
        ScaleMode mode
    )
    {
        ArgumentNullException.ThrowIfNull(quantity);
        if (mode == ScaleMode.ToTaste && scale != Rational.One)
        {
            return new WeightViewAmount(
                ScaleModeDisplay.Display(quantity, scale, mode, units, tolerance),
                IsEstimate: false
            );
        }
        if (mode == ScaleMode.Fixed)
        {
            scale = Rational.One;
        }
        var scaled = quantity.Scale(scale);
        if (
            estimate is not null
            && scaled.Kind != QuantityKind.ToTaste
            && scaled.Dimension != Dimension.Mass
            && !IsUnderATablespoon(scaled)
            && DisplayWeight(estimate, scale, units) is { } weight
        )
        {
            return new WeightViewAmount(weight, IsEstimate: estimate.Source == WeightSource.Usda);
        }
        return new WeightViewAmount(
            ScaleModeDisplay.Display(quantity, scale, mode, units, tolerance),
            IsEstimate: false
        );
    }

    private static bool IsUnderATablespoon(Quantity scaled) =>
        scaled.Dimension == Dimension.Volume
        && scaled.ConvertTo(Unit.Milliliter) is var ml
        && (ml.Hi ?? ml.Lo) < Unit.Tablespoon.ToBase;

    private static DisplayedQuantity? DisplayWeight(
        FoodWeight estimate,
        Rational scale,
        UnitSystem units
    )
    {
        Func<Rational, DisplayAmount> mass =
            units == UnitSystem.Us
                ? grams => UsWeightDisplay.RoundOunces(grams / Unit.Ounce.ToBase)
                : MetricDisplay.RoundMass;
        var low = mass(estimate.Grams * scale);
        if (low.Form == DisplayForm.Pinch)
        {
            return null;
        }
        return estimate.GramsTo is { } to
            ? new DisplayedQuantity(QuantityKind.Range, low, mass(to * scale))
            : new DisplayedQuantity(QuantityKind.Exact, low, null);
    }
}
