namespace KungFood.Kitchen.Tests;

/// <param name="Estimate">The weight the API gives for the stored amount, or null when it gives none.</param>
public sealed record WeightViewFixtureRow(
    string Id,
    Quantity Input,
    FoodWeight? Estimate,
    Rational Scale,
    UnitSystem Units,
    string ExpectedText,
    bool ExpectedEstimate
)
{
    public override string ToString() => Id;
}
