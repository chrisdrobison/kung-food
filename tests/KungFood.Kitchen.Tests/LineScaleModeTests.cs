namespace KungFood.Kitchen.Tests;

public class LineScaleModeTests
{
    public static IEnumerable<LineScaleModeFixtureRow> GetRows() => LineScaleModeFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_gets_the_mode_the_golden_table_says(LineScaleModeFixtureRow row)
    {
        await Assert
            .That(LineScaleModeResolver.ResolveScaleMode(row.FoodMode, row.LineNote))
            .IsEqualTo(row.ExpectedMode)
            .Because($"row '{row.Id}'");
    }
}
