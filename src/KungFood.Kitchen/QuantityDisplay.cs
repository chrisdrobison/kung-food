namespace KungFood.Kitchen;

/// <summary>
/// Shows a quantity in a unit system view: converts within its dimension, then rounds for display.
/// The tolerance applies to US volumes and to metric volumes under a tablespoon. Volume is never converted to weight here.
/// </summary>
public static class QuantityDisplay
{
    public static DisplayedQuantity Display(Quantity quantity, UnitSystem view) =>
        Display(quantity, view, DisplayTolerance.Default);

    public static DisplayedQuantity Display(Quantity quantity, UnitSystem view, Rational tolerance)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance.Sign, nameof(tolerance));
        if (quantity.Kind == QuantityKind.ToTaste)
        {
            return new DisplayedQuantity(quantity.Kind, null, null);
        }
        return (quantity.Dimension, view) switch
        {
            (Dimension.Count, _) => DisplayRangeEnds(quantity, CountDisplay.RoundCount),
            (Dimension.Volume, UnitSystem.Us) => UsVolumeDisplay.Display(
                quantity.ConvertTo(Unit.Teaspoon),
                tolerance
            ),
            (Dimension.Volume, UnitSystem.Metric) => DisplayRangeEnds(
                quantity.ConvertTo(Unit.Milliliter),
                ml => MetricDisplay.RoundVolume(ml, tolerance)
            ),
            (Dimension.Mass, UnitSystem.Us) => DisplayRangeEnds(
                quantity.ConvertTo(Unit.Ounce),
                UsWeightDisplay.RoundOunces
            ),
            (Dimension.Mass, UnitSystem.Metric) => DisplayRangeEnds(
                quantity.ConvertTo(Unit.Gram),
                MetricDisplay.RoundMass
            ),
            _ => throw new ArgumentException(
                $"{quantity.Dimension} quantities cannot be displayed.",
                nameof(quantity)
            ),
        };
    }

    private static DisplayedQuantity DisplayRangeEnds(
        Quantity quantity,
        Func<Rational, DisplayAmount> display
    ) => new(quantity.Kind, display(quantity.Lo), quantity.Hi is { } hi ? display(hi) : null);
}
