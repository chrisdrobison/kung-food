namespace KungFood.Kitchen.Tests;

internal sealed record ConversionCase(Quantity Quantity, Unit Target)
{
    public override string ToString() => $"{DisplayCase.Describe(Quantity)} to {Target.Code}";
}
