namespace KungFood.Kitchen.Tests;

public sealed record LineScaleModeRow(
    string Id,
    ScaleMode FoodMode,
    string? LineNote,
    ScaleMode ExpectedMode
)
{
    public override string ToString() => Id;
}
