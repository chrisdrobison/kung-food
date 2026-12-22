namespace KungFood.Kitchen;

/// <summary>Display rounding for US customary weights. The amount is in ounces.</summary>
internal static class UsWeightDisplay
{
    private static readonly Rational Quarter = new(1, 4);
    private static readonly Rational Half = new(1, 2);
    private static readonly Rational Third = new(1, 3);
    private static readonly Rational Pound = 16;

    public static DisplayAmount RoundOunces(Rational ounces)
    {
        if (ounces.Sign == 0)
        {
            return BuildDisplayAmount(true, new DisplayTerm(Rational.Zero, Unit.Ounce));
        }
        var pounds = ounces / Pound;
        if (
            RationalRounding.IsMultipleOf(pounds, Quarter)
            || RationalRounding.IsMultipleOf(pounds, Third)
        )
        {
            return BuildDisplayAmount(true, new DisplayTerm(pounds, Unit.Pound));
        }
        var step =
            ounces < Rational.One ? Quarter
            : ounces < Pound ? Half
            : Rational.One;
        var rounded = RationalRounding.RoundToNearest(ounces, step);
        if (rounded.Sign == 0)
        {
            return new DisplayAmount(DisplayForm.Pinch, [], IsExact: false);
        }
        var isExact = rounded == ounces;
        var roundedPounds = rounded / Pound;
        if (RationalRounding.IsMultipleOf(roundedPounds, Quarter))
        {
            return BuildDisplayAmount(isExact, new DisplayTerm(roundedPounds, Unit.Pound));
        }
        if (rounded < Pound)
        {
            return BuildDisplayAmount(isExact, new DisplayTerm(rounded, Unit.Ounce));
        }
        var whole = new Rational(RationalRounding.Floor(roundedPounds));
        return BuildDisplayAmount(
            isExact,
            new DisplayTerm(whole, Unit.Pound),
            new DisplayTerm(rounded - whole * Pound, Unit.Ounce)
        );
    }

    private static DisplayAmount BuildDisplayAmount(bool isExact, params DisplayTerm[] terms) =>
        new(DisplayForm.Measure, terms, isExact);
}
