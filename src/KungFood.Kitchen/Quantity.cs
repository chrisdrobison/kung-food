namespace KungFood.Kitchen;

public sealed record Quantity
{
    private Quantity(QuantityKind kind, Rational lo, Rational? hi, Unit? unit)
    {
        Kind = kind;
        Lo = lo;
        Hi = hi;
        Unit = unit;
    }

    public QuantityKind Kind { get; }

    public Rational Lo { get; }

    public Rational? Hi { get; }

    public Unit? Unit { get; }

    public Dimension Dimension => Unit?.Dimension ?? Dimension.Count;

    public static Quantity Exact(Rational amount, Unit? unit = null) =>
        new(QuantityKind.Exact, NonNegative(amount), null, unit);

    public static Quantity Approximate(Rational amount, Unit? unit = null) =>
        new(QuantityKind.Approximate, NonNegative(amount), null, unit);

    public static Quantity Range(Rational lo, Rational hi, Unit? unit = null)
    {
        NonNegative(lo);
        if (hi < lo)
        {
            throw new ArgumentException("The high end of a range cannot be below its low end.", nameof(hi));
        }
        return new(QuantityKind.Range, lo, hi, unit);
    }

    public static Quantity ToTaste() => new(QuantityKind.ToTaste, Rational.Zero, null, null);

    public Quantity Scale(Rational factor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(factor.Sign);
        return Kind == QuantityKind.ToTaste ? this : new(Kind, Lo * factor, Hi * factor, Unit);
    }

    public static Quantity operator *(Quantity quantity, Rational factor) => quantity.Scale(factor);

    private static Rational NonNegative(Rational amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount.Sign, nameof(amount));
        return amount;
    }
}
