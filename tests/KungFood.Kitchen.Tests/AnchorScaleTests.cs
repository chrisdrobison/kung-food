namespace KungFood.Kitchen.Tests;

public class AnchorScaleTests
{
    public static IEnumerable<AnchorFixtureRow> Rows() =>
        AnchorFixtures.Rows.Where(r => r.By == "unit");

    public static IEnumerable<AnchorFixtureRow> WeightRows() =>
        AnchorFixtures.Rows.Where(r => r.By == "weight");

    public static IEnumerable<AnchorFixtureRow> EachRows() =>
        AnchorFixtures.Rows.Where(r => r.By == "each");

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task Every_row_scales_as_the_golden_table_says(AnchorFixtureRow row)
    {
        var factor = AnchorScale.CalculateFactor(row.Line, row.Have, row.HaveUnit);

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
    [MethodDataSource(nameof(WeightRows))]
    public async Task Every_by_weight_row_scales_as_the_golden_table_says(AnchorFixtureRow row)
    {
        var factor = AnchorScale.CalculateFactorByWeight(
            row.Line,
            row.Have,
            row.HaveUnit!,
            row.PerLine!.Value
        );

        await AssertRow(row, factor);
    }

    [Test]
    [MethodDataSource(nameof(EachRows))]
    public async Task Every_by_each_row_scales_as_the_golden_table_says(AnchorFixtureRow row)
    {
        var factor = AnchorScale.CalculateFactorByEach(row.Line, row.Have, row.PerLine!.Value);

        await AssertRow(row, factor);
    }

    private static async Task AssertRow(AnchorFixtureRow row, Rational? factor)
    {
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
        await Assert.That(Rows().Count()).IsGreaterThanOrEqualTo(30);
    }
}
