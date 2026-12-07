namespace KungFood.Kitchen;

public enum DisplayForm
{
    Measure,
    Pinch,
}

public sealed record DisplayTerm(Rational Amount, Unit Unit);

/// <param name="Terms">At most two terms, largest first. Empty for a pinch.</param>
/// <param name="IsExact">True when the terms add up to the scaled amount with no rounding.</param>
public sealed record DisplayAmount(DisplayForm Form, IReadOnlyList<DisplayTerm> Terms, bool IsExact);

/// <param name="Low">The amount, or the low end of a range. Null for to-taste.</param>
/// <param name="High">The high end of a range only.</param>
public sealed record DisplayedQuantity(QuantityKind Kind, DisplayAmount? Low, DisplayAmount? High)
{
    public string Text => DisplayText.Render(this);
}
