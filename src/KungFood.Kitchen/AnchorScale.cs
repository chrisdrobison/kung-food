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
    /// The amount on hand over the line's amount, converted exactly within one dimension (a count against a count, with no unit). A range counts its low end and an approximate amount its amount.
    /// Nothing for a to-taste line, a line of zero, an amount on hand of zero or less, or two different dimensions.
    /// </summary>
    public static Rational? Factor(Quantity line, Rational have, Unit? haveUnit)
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
    /// The multiplier to offer for a factor: the nearest of ¼, ⅓, ½, ⅔, ¾ and every half from 1 to 10, when it is not the factor itself and is within a tenth of it. Two equally near give the smaller.
    /// </summary>
    public static Rational? Offer(Rational factor)
    {
        var nearest = Multipliers[0];
        foreach (var multiplier in Multipliers)
        {
            if (Distance(multiplier, factor) < Distance(nearest, factor))
            {
                nearest = multiplier;
            }
        }
        return nearest != factor && Distance(nearest, factor) / factor <= Tolerance
            ? nearest
            : null;
    }

    private static Rational Distance(Rational a, Rational b) => a > b ? a - b : b - a;
}
