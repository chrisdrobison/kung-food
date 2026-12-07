namespace KungFood.Kitchen.Tests;

internal sealed record OrderedPair(
    Quantity Lower,
    Quantity Upper,
    UnitSystem View,
    Rational Tolerance
)
{
    public override string ToString() =>
        $"{Scenario.Describe(Lower)} then {Scenario.Describe(Upper)} shown in {View} at tolerance {Tolerance}";
}
