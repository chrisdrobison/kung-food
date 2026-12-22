namespace KungFood.Kitchen.Tests;

public class SubRecipeScaleTests
{
    public static IEnumerable<SubRecipeFixtureRow> GetRows() => SubRecipeFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_scales_as_the_golden_table_says(SubRecipeFixtureRow row)
    {
        var factor = SubRecipeScale.CalculateFactor(
            row.Line,
            row.Food,
            row.YieldAmount,
            row.YieldUnit
        );

        await Assert.That(factor).IsEqualTo(row.ExpectedFactor).Because($"row '{row.Id}' factor");
    }

    [Test]
    public async Task The_golden_table_has_its_rows()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(50);
    }
}
