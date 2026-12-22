namespace KungFood.Kitchen.Tests;

public sealed record DisplayFixtureRow(
    string Id,
    Quantity Input,
    Rational Scale,
    UnitSystem View,
    CountNames? Names,
    Rational Tolerance,
    string ExpectedStructure,
    string ExpectedText
)
{
    public override string ToString() => Id;
}
