namespace KungFood.Kitchen.Tests;

/// <param name="Unsized">The food's own default for a count with no size or piece word, or null.</param>
public sealed record ShoppingFixtureRow(
    string Id,
    string Food,
    IReadOnlyList<ShoppingLine> Lines,
    IReadOnlyList<WeightPortion> Portions,
    string? Unsized,
    ShoppingAmount Expected
)
{
    public override string ToString() => Id;
}
