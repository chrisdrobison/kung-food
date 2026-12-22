namespace KungFood.Kitchen.Tests;

public class LineScaleModeTests
{
    public static IEnumerable<LineScaleModeRow> Rows() => LineScaleModeFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task Every_row_gets_the_mode_the_golden_table_says(LineScaleModeRow row)
    {
        await Assert
            .That(LineScaleModeResolver.ResolveScaleMode(row.FoodMode, row.LineNote))
            .IsEqualTo(row.ExpectedMode)
            .Because($"row '{row.Id}'");
    }
}
