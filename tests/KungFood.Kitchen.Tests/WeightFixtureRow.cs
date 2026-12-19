namespace KungFood.Kitchen.Tests;

/// <param name="Portions">The food's USDA portions.</param>
/// <param name="Household">The household's weights for the food, each for one of its measure.</param>
/// <param name="Unsized">The food's own default for a count with no size or piece word, or null.</param>
/// <param name="Expected">The weight the table expects, or null when the table says there is none. Its basis and source are checked only when the row states them.</param>
public sealed record WeightFixtureRow(
    string Id,
    string Food,
    string Text,
    Quantity? Quantity,
    IReadOnlyList<WeightPortion> Portions,
    IReadOnlyList<WeightPortion> Household,
    string? Unsized,
    FoodWeight? Expected
)
{
    public IReadOnlyList<WeightPortion> Merged => HouseholdPortions.Merge(Portions, Household);

    public override string ToString() => Id;
}
