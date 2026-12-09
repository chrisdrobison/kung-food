namespace KungFood.Kitchen.Tests;

/// <param name="Wanted">The servings asked for; when null, <paramref name="Factor"/> is given instead.</param>
public sealed record ServingsFixtureRow(
    string Id,
    Rational BaseAmount,
    Rational? BaseTo,
    Rational? Wanted,
    Rational? Factor,
    bool Refused,
    Rational? ExpectedFactor,
    Rational? ExpectedAmount,
    Rational? ExpectedTo,
    string? ExpectedText
)
{
    public override string ToString() => Id;
}
