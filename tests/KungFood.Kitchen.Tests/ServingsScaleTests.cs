namespace KungFood.Kitchen.Tests;

public class ServingsScaleTests
{
    public static IEnumerable<ServingsFixtureRow> GetRows() => ServingsFixtures.Rows;

    private static ScaledYield Run(ServingsFixtureRow row, out Rational factor)
    {
        factor = row.Wanted is { } wanted
            ? ServingsScale.CalculateFactor(row.BaseAmount, wanted)
            : row.Factor!.Value;
        return ServingsScale.ScaleYield(row.BaseAmount, row.BaseTo, factor);
    }

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_scales_as_the_golden_table_says(ServingsFixtureRow row)
    {
        if (row.Refused)
        {
            await Assert
                .That(() => Run(row, out _))
                .Throws<ArgumentOutOfRangeException>()
                .Because($"row '{row.Id}' is refused");
            return;
        }

        var scaled = Run(row, out var factor);

        if (row.ExpectedFactor is { } expectedFactor)
        {
            await Assert.That(factor).IsEqualTo(expectedFactor).Because($"row '{row.Id}' factor");
        }
        await Assert
            .That(scaled.Amount)
            .IsEqualTo(row.ExpectedAmount!.Value)
            .Because($"row '{row.Id}' amount");
        await Assert.That(scaled.AmountTo).IsEqualTo(row.ExpectedTo).Because($"row '{row.Id}' to");
        await Assert
            .That(ServingsScale.FormatYield(scaled))
            .IsEqualTo(row.ExpectedText)
            .Because($"row '{row.Id}' text");
    }

    [Test]
    public async Task The_golden_table_has_its_rows()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(15);
    }

    [Test]
    public async Task Scaling_a_yield_by_its_own_factor_back_gives_the_base()
    {
        var factor = ServingsScale.CalculateFactor(new Rational(7), new Rational(10));
        var there = ServingsScale.ScaleYield(new Rational(7), new Rational(9), factor);
        var back = ServingsScale.ScaleYield(there.Amount, there.AmountTo, new Rational(1) / factor);

        await Assert.That(back.Amount).IsEqualTo(new Rational(7));
        await Assert.That(back.AmountTo).IsEqualTo(new Rational(9));
    }
}
