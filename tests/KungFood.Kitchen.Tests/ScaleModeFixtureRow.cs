namespace KungFood.Kitchen.Tests;

/// <param name="Weight">The weight the API gives for the stored amount; read only in the weight view.</param>
public sealed record ScaleModeFixtureRow(
    string Id,
    Quantity Input,
    Rational Scale,
    ScaleMode Mode,
    string View,
    CountNames? Names,
    FoodWeight? Weight,
    string ExpectedText,
    bool ExpectedTasteAndAdjust,
    bool ExpectedNotScaled
)
{
    public override string ToString() => Id;
}
