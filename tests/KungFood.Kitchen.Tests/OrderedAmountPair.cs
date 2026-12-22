namespace KungFood.Kitchen.Tests;

internal sealed record OrderedAmountPair(
    Quantity Lower,
    Quantity Upper,
    UnitSystem View,
    Rational Tolerance
)
{
    public override string ToString() =>
        $"{DisplayCase.Describe(Lower)} then {DisplayCase.Describe(Upper)} shown in {View} at tolerance {Tolerance}";
}
