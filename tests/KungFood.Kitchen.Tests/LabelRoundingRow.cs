namespace KungFood.Kitchen.Tests;

public sealed record LabelRoundingRow(string Id, Nutrient Nutrient, Rational Amount, string Shown)
{
    public override string ToString() => Id;
}
