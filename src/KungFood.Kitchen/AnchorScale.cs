namespace KungFood.Kitchen;

/// <summary>Scaling from the amount of one ingredient on hand: the exact factor, and the sensible multiplier to offer for it.</summary>
public static class AnchorScale
{
    private static readonly Rational Tolerance = new(1, 10);

    private static readonly Rational[] Multipliers =
    [
        new(1, 4),
        new(1, 3),
        new(1, 2),
        new(2, 3),
        new(3, 4),
        .. Enumerable.Range(2, 19).Select(halves => new Rational(halves, 2)),
    ];

    /// <summary>
    /// The amount on hand over the line's amount (the low end of a range), within one dimension. Null for a to-taste line, two dimensions,
    /// or an amount of zero or less.
    /// </summary>
    public static Rational? CalculateFactor(Quantity line, Rational have, Unit? haveUnit)
    {
        if (line.Kind == QuantityKind.ToTaste || line.Lo.Sign <= 0 || have.Sign <= 0)
        {
            return null;
        }
        if (line.Dimension != (haveUnit?.Dimension ?? Dimension.Count))
        {
            return null;
        }
        return line.Unit is { } lineUnit && haveUnit is not null
            ? have * haveUnit.ToBase / (line.Lo * lineUnit.ToBase)
            : have / line.Lo;
    }

    /// <summary>
    /// The weight on hand over the line's weight in grams, for a line written as a count or a volume. Null for any other line, or a weight
    /// of zero or less.
    /// </summary>
    public static Rational? CalculateFactorByWeight(
        Quantity line,
        Rational have,
        Unit haveUnit,
        Rational lineGrams
    ) =>
        IsCountable(line)
        && have.Sign > 0
        && haveUnit.Dimension == Dimension.Mass
        && lineGrams.Sign > 0
            ? have * haveUnit.ToBase / lineGrams
            : null;

    /// <summary>
    /// A weight on hand over the line's low end times the weight of one, both in the same weight unit, for a line written as a count or a volume.
    /// Nothing for the cases <see cref="CalculateFactorByWeight"/> refuses, or a weight of one of zero or less.
    /// </summary>
    public static Rational? CalculateFactorByEach(Quantity line, Rational have, Rational each) =>
        IsCountable(line) && have.Sign > 0 && each.Sign > 0 ? have / (line.Lo * each) : null;

    private static bool IsCountable(Quantity line) =>
        line.Kind != QuantityKind.ToTaste && line.Lo.Sign > 0 && line.Dimension != Dimension.Mass;

    /// <summary>
    /// The multiplier to offer for a factor: the nearest of ¼, ⅓, ½, ⅔, ¾ and every half from 1 to 10, when it is not the factor itself and is within a tenth of it. Two equally near give the smaller.
    /// </summary>
    public static Rational? OfferMultiplier(Rational factor)
    {
        var nearest = Multipliers[0];
        foreach (var multiplier in Multipliers)
        {
            if (MeasureDistance(multiplier, factor) < MeasureDistance(nearest, factor))
            {
                nearest = multiplier;
            }
        }
        return nearest != factor && MeasureDistance(nearest, factor) / factor <= Tolerance
            ? nearest
            : null;
    }

    private static Rational MeasureDistance(Rational a, Rational b) => a > b ? a - b : b - a;
}
