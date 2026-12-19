namespace KungFood.Kitchen;

/// <summary>
/// Shows a scaled line by its <see cref="ScaleMode"/> (see <see cref="LineScaleMode"/>). Factor 1 changes nothing. A discrete count
/// that scales to a fraction shows the whole numbers around it (at least 1 below), as a range. A sublinear amount shows as a
/// linear one; <see cref="TasteAndAdjust"/> says whether to tell the cook to taste and adjust. A fixed amount is shown as written
/// and <see cref="NotScaled"/> says so; a to-taste line reads "to taste" when scaled.
/// </summary>
public static class ScaleModeDisplay
{
    public static DisplayedQuantity Display(
        Quantity quantity,
        Rational factor,
        ScaleMode mode,
        UnitSystem view
    ) => Display(quantity, factor, mode, view, DisplayTolerance.Default);

    public static DisplayedQuantity Display(
        Quantity quantity,
        Rational factor,
        ScaleMode mode,
        UnitSystem view,
        Rational tolerance
    )
    {
        ArgumentNullException.ThrowIfNull(quantity);
        if (factor != Rational.One)
        {
            if (mode == ScaleMode.ToTaste)
            {
                return new DisplayedQuantity(QuantityKind.ToTaste, null, null);
            }
            if (mode == ScaleMode.Fixed)
            {
                return QuantityDisplay.Display(quantity, view, tolerance);
            }
        }
        var scaled = quantity.Scale(factor);
        return Discrete(scaled, factor, mode) ?? QuantityDisplay.Display(scaled, view, tolerance);
    }

    public static bool TasteAndAdjust(Quantity quantity, Rational factor, ScaleMode mode)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return mode == ScaleMode.Sublinear
            && factor > Rational.One
            && quantity.Kind != QuantityKind.ToTaste
            && (quantity.Hi ?? quantity.Lo).Sign > 0;
    }

    public static bool NotScaled(Quantity quantity, Rational factor, ScaleMode mode)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return mode == ScaleMode.Fixed
            && factor != Rational.One
            && quantity.Kind != QuantityKind.ToTaste
            && (quantity.Hi ?? quantity.Lo).Sign > 0;
    }

    internal static DisplayedQuantity? Discrete(Quantity scaled, Rational factor, ScaleMode mode)
    {
        if (
            mode != ScaleMode.Discrete
            || factor == Rational.One
            || scaled.Unit is not null
            || scaled.Kind == QuantityKind.ToTaste
            || (IsWhole(scaled.Lo) && IsWhole(scaled.Hi ?? scaled.Lo))
        )
        {
            return null;
        }
        var floor = new Rational(RationalRounding.Floor(scaled.Lo));
        var low =
            IsWhole(scaled.Lo) ? scaled.Lo
            : floor < Rational.One ? Rational.One
            : floor;
        var highEnd = scaled.Hi ?? scaled.Lo;
        var high = IsWhole(highEnd) ? highEnd : new Rational(RationalRounding.Ceiling(highEnd));
        return low == high
            ? new DisplayedQuantity(QuantityKind.Exact, Whole(low), null)
            : new DisplayedQuantity(QuantityKind.Range, Whole(low), Whole(high));
    }

    private static bool IsWhole(Rational amount) => amount.Denominator.IsOne;

    private static DisplayAmount Whole(Rational amount) =>
        new(DisplayForm.Measure, [new DisplayTerm(amount, null)], true);
}
