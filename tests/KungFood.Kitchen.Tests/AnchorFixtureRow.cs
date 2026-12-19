namespace KungFood.Kitchen.Tests;

/// <param name="Line">The ingredient line's quantity.</param>
/// <param name="Have">The amount on hand, with its unit (none for a count).</param>
/// <param name="By">How the amount on hand is compared: "unit" (the same dimension), "weight" (a weight against a line's grams) or "each" (a weight per one of the line).</param>
/// <param name="PerLine">The line's grams for "weight", the weight of one for "each", none for "unit".</param>
/// <param name="Refused">True when there is no factor.</param>
public sealed record AnchorFixtureRow(
    string Id,
    Quantity Line,
    Rational Have,
    Unit? HaveUnit,
    string By,
    Rational? PerLine,
    bool Refused,
    Rational? ExpectedFactor,
    Rational? ExpectedOffer
)
{
    public override string ToString() => Id;
}
