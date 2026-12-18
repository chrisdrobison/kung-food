namespace KungFood.Kitchen.Tests;

/// <param name="Line">The ingredient line's quantity.</param>
/// <param name="Have">The amount on hand, with its unit (none for a count).</param>
/// <param name="Refused">True when there is no factor.</param>
public sealed record AnchorFixtureRow(
    string Id,
    Quantity Line,
    Rational Have,
    Unit? HaveUnit,
    bool Refused,
    Rational? ExpectedFactor,
    Rational? ExpectedOffer
)
{
    public override string ToString() => Id;
}
