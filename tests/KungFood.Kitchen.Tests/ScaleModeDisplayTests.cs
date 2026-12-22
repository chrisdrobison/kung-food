namespace KungFood.Kitchen.Tests;

public class ScaleModeDisplayTests
{
    public static IEnumerable<ScaleModeFixtureRow> GetRows() => ScaleModeFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_shows_as_the_golden_table_says(ScaleModeFixtureRow row)
    {
        string text;
        if (row.View == "weight")
        {
            var shown = WeightViewDisplay.Display(
                row.Input,
                row.Weight,
                row.Scale,
                UnitSystem.Metric,
                DisplayTolerance.Default,
                row.Mode
            );
            text = (shown.IsEstimate ? "~" : "") + shown.Shown.Render(row.Names);
        }
        else
        {
            var view = row.View == "metric" ? UnitSystem.Metric : UnitSystem.Us;
            text = ScaleModeDisplay.Display(row.Input, row.Scale, row.Mode, view).Render(row.Names);
        }

        await Assert.That(text).IsEqualTo(row.ExpectedText).Because($"row '{row.Id}' text");
        await Assert
            .That(ScaleModeDisplay.ShouldTasteAndAdjust(row.Input, row.Scale, row.Mode))
            .IsEqualTo(row.ExpectedTasteAndAdjust)
            .Because($"row '{row.Id}' flag");
        await Assert
            .That(ScaleModeDisplay.IsNotScaled(row.Input, row.Scale, row.Mode))
            .IsEqualTo(row.ExpectedNotScaled)
            .Because($"row '{row.Id}' not-scaled flag");
    }
}
