namespace KungFood.Kitchen.Tests;

public class PanScaleTests
{
    public static IEnumerable<PanFixtureRow> GetRows() => PanFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_scales_as_the_golden_table_says(PanFixtureRow row)
    {
        var factor = PanScale.CalculateFactor(row.Recipe, row.Yours);

        await Assert.That(factor).IsEqualTo(row.ExpectedFactor).Because($"row '{row.Id}' factor");
        if (factor is { } found)
        {
            await Assert
                .That(AnchorScale.OfferMultiplier(found))
                .IsEqualTo(row.ExpectedOffer)
                .Because($"row '{row.Id}' offer");
        }
        else
        {
            await Assert.That(row.Refused).IsTrue().Because($"row '{row.Id}' is refused");
        }
    }

    [Test]
    public async Task The_golden_table_has_its_rows()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(15);
    }
}
