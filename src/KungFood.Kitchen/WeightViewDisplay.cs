namespace KungFood.Kitchen;

/// <summary>
/// Shows an ingredient line by weight. A weight the line states is shown as the metric view shows it.
/// A volume under one US tablespoon after scaling stays a volume. Otherwise an estimated weight, which is
/// linear in the amount, is scaled and shown as a metric weight, marked as an estimate. A line with no weight
/// shows as the metric view shows it.
/// </summary>
public static class WeightViewDisplay
{
    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale
    ) => Display(quantity, estimate, scale, DisplayTolerance.Default);

    public static WeightViewAmount Display(
        Quantity quantity,
        FoodWeight? estimate,
        Rational scale,
        Rational tolerance
    )
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var scaled = quantity.Scale(scale);
        if (
            estimate is not null
            && scaled.Kind != QuantityKind.ToTaste
            && scaled.Dimension != Dimension.Mass
            && !IsUnderATablespoon(scaled)
            && Weight(estimate, scale) is { } weight
        )
        {
            return new WeightViewAmount(weight, IsEstimate: true);
        }
        return new WeightViewAmount(
            QuantityDisplay.Display(scaled, UnitSystem.Metric, tolerance),
            IsEstimate: false
        );
    }

    private static bool IsUnderATablespoon(Quantity scaled) =>
        scaled.Dimension == Dimension.Volume
        && scaled.ConvertTo(Unit.Milliliter) is var ml
        && (ml.Hi ?? ml.Lo) < Unit.Tablespoon.ToBase;

    private static DisplayedQuantity? Weight(FoodWeight estimate, Rational scale)
    {
        var low = MetricDisplay.Mass(estimate.Grams * scale);
        if (low.Form == DisplayForm.Pinch)
        {
            return null;
        }
        return estimate.GramsTo is { } to
            ? new DisplayedQuantity(QuantityKind.Range, low, MetricDisplay.Mass(to * scale))
            : new DisplayedQuantity(QuantityKind.Exact, low, null);
    }
}
