namespace KungFood.Kitchen.Tests;

public class WeightViewDisplayTests
{
    public static IEnumerable<WeightViewFixtureRow> GetRows() => WeightViewFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_shows_as_the_golden_table_says(WeightViewFixtureRow row)
    {
        var shown = WeightViewDisplay.Display(row.Input, row.Estimate, row.Scale, row.Units);

        await Assert.That(shown.Text).IsEqualTo(row.ExpectedText).Because($"row '{row.Id}' text");
        await Assert
            .That(shown.IsEstimate)
            .IsEqualTo(row.ExpectedEstimate)
            .Because($"row '{row.Id}' estimate");
    }

    [Test]
    public async Task The_golden_table_covers_every_branch_ranges_and_kilograms()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(60);
        await Assert.That(GetRows().Count(r => r.ExpectedEstimate)).IsGreaterThan(10);
        await Assert.That(GetRows().Count(r => !r.ExpectedEstimate)).IsGreaterThan(10);
        await Assert.That(GetRows().Count(r => r.Estimate?.GramsTo is not null)).IsGreaterThan(2);
        await Assert.That(GetRows().Count(r => r.ExpectedText.Contains("kg"))).IsGreaterThan(2);
        await Assert.That(GetRows().Count(r => r.Units == UnitSystem.Us)).IsGreaterThan(30);
        await Assert.That(GetRows().Count(r => r.ExpectedText.Contains("lb"))).IsGreaterThan(5);
    }

    [Test]
    public async Task A_line_without_an_estimate_shows_exactly_as_the_metric_view_does()
    {
        foreach (var row in GetRows().Where(r => r.Estimate is null))
        {
            var metric = QuantityDisplay.Display(row.Input.Scale(row.Scale), row.Units);

            await Assert
                .That(WeightViewDisplay.Display(row.Input, null, row.Scale, row.Units).Text)
                .IsEqualTo(metric.Text)
                .Because($"row '{row.Id}'");
        }
    }

    [Test]
    public async Task The_estimate_marks_only_a_weight_that_was_not_stated()
    {
        foreach (var row in GetRows().Where(r => r.Input.Dimension == Dimension.Mass))
        {
            await Assert.That(row.ExpectedEstimate).IsFalse().Because($"row '{row.Id}'");
        }
    }
}
