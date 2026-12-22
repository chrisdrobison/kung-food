namespace KungFood.Kitchen.Tests;

public sealed record LabelRoundingFixtureRow(
    string Id,
    Nutrient Nutrient,
    Rational Amount,
    string Shown
)
{
    public override string ToString() => Id;
}
