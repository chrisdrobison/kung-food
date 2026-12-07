namespace KungFood.Kitchen.Tests;

internal sealed record ConversionCase(Quantity Quantity, Unit Target)
{
    public override string ToString() => $"{Scenario.Describe(Quantity)} to {Target.Code}";
}
