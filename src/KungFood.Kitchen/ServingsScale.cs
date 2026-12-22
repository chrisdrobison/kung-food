namespace KungFood.Kitchen;

/// <summary>Scaling by servings: the exact factor for a wanted yield, and a yield scaled by a factor.</summary>
public static class ServingsScale
{
    /// <summary>The factor that turns the base yield amount into the wanted one. Refuses a base or a wanted amount of zero or less.</summary>
    public static Rational CalculateFactor(Rational baseAmount, Rational wanted)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(baseAmount.Sign, nameof(baseAmount));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wanted.Sign, nameof(wanted));
        return wanted / baseAmount;
    }

    /// <summary>The amount, and the high end of a range, times the factor. Refuses a factor of zero or less.</summary>
    public static ScaledYield ScaleYield(Rational amount, Rational? amountTo, Rational factor)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factor.Sign, nameof(factor));
        return new ScaledYield(amount * factor, amountTo is { } to ? to * factor : null);
    }

    /// <summary>The yield as shown, rounded as a count is: to the nearest half, never zero for a nonzero amount.</summary>
    public static string FormatYield(ScaledYield yield) =>
        QuantityDisplay
            .Display(
                yield.AmountTo is { } to
                    ? Quantity.Range(yield.Amount, to)
                    : Quantity.Exact(yield.Amount),
                UnitSystem.Us
            )
            .Text;
}
