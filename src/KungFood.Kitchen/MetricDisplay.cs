namespace KungFood.Kitchen;

/// <summary>
/// Display rounding for metric volumes and masses. The amount is in mL or g.
/// A volume under one US tablespoon is shown in teaspoons.
/// </summary>
internal static class MetricDisplay
{
    private sealed record Band(Rational UpTo, Rational Step);

    private static readonly Rational Thousand = 1000;

    private static readonly Band[] VolumeBands = [new(30, 1), new(100, 5), new(250, 10)];

    private static readonly Band[] MassBands = [new(10, 1), new(100, 5), new(500, 10)];

    private static readonly Rational LastStep = 25;

    public static DisplayAmount RoundVolume(Rational milliliters, Rational tolerance) =>
        milliliters.Sign > 0 && milliliters < Unit.Tablespoon.ToBase
            ? UsVolumeDisplay.RoundTeaspoons(milliliters / Unit.Teaspoon.ToBase, tolerance)
            : Round(milliliters, VolumeBands, Unit.Milliliter, Unit.Liter);

    public static DisplayAmount RoundMass(Rational grams) =>
        Round(grams, MassBands, Unit.Gram, Unit.Kilogram);

    private static DisplayAmount Round(Rational amount, Band[] bands, Unit small, Unit large)
    {
        if (amount.Sign == 0)
        {
            return BuildDisplayAmount(Rational.Zero, small, isExact: true);
        }
        var step = bands.FirstOrDefault(b => amount <= b.UpTo)?.Step ?? LastStep;
        var rounded = RationalRounding.RoundToNearest(amount, step);
        if (rounded.Sign == 0)
        {
            return new DisplayAmount(DisplayForm.Pinch, [], IsExact: false);
        }
        var unit = rounded >= Thousand ? large : small;
        return BuildDisplayAmount(rounded / unit.ToBase, unit, rounded == amount);
    }

    private static DisplayAmount BuildDisplayAmount(Rational amount, Unit unit, bool isExact) =>
        new(DisplayForm.Measure, [new DisplayTerm(amount, unit)], isExact);
}
