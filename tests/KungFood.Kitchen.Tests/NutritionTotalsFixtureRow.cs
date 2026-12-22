namespace KungFood.Kitchen.Tests;

public sealed record NutritionTotalsFixtureRow(
    string Id,
    Rational? Servings,
    IReadOnlyList<NutritionLine> Lines,
    IReadOnlyList<NutrientTotal> Expected
)
{
    public override string ToString() => Id;
}
