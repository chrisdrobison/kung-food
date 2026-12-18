namespace KungFood.Kitchen.Tests;

/// <param name="Line">The line's quantity, or null for a line with no amount.</param>
/// <param name="Food">The line's food words.</param>
/// <param name="YieldAmount">The linked recipe's yield amount, or null.</param>
/// <param name="YieldUnit">The linked recipe's yield unit words, or null.</param>
/// <param name="ExpectedFactor">The exact factor, or null when there is none.</param>
public sealed record SubRecipeFixtureRow(
    string Id,
    Quantity? Line,
    string? Food,
    Rational? YieldAmount,
    string? YieldUnit,
    Rational? ExpectedFactor
)
{
    public override string ToString() => Id;
}
