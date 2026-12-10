namespace KungFood.Kitchen.Tests;

/// <param name="Unsized">The food's own default for a count with no size or piece word, or null.</param>
/// <param name="Expected">The weight the table expects, or null when the table says there is none.</param>
public sealed record WeightFixtureRow(
    string Id,
    string Food,
    string Text,
    Quantity? Quantity,
    IReadOnlyList<WeightPortion> Portions,
    string? Unsized,
    FoodWeight? Expected
)
{
    public override string ToString() => Id;
}
