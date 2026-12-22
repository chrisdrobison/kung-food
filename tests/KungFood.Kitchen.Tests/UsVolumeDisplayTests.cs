namespace KungFood.Kitchen.Tests;

public class UsVolumeDisplayTests
{
    public static IEnumerable<DisplayFixtureRow> GetRows() =>
        DisplayFixtures.Rows.Where(IsUsVolumeInUsView);

    private static bool IsUsVolumeInUsView(DisplayFixtureRow row) =>
        row.View == UnitSystem.Us
        && row.Input.Unit is { Dimension: Dimension.Volume, System: UnitSystem.Us };

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_us_volume_row_displays_as_the_golden_table_says(DisplayFixtureRow row)
    {
        var displayed = UsVolumeDisplay.Display(row.Input.Scale(row.Scale), row.Tolerance);

        await Assert
            .That(DisplayFixtures.Describe(displayed))
            .IsEqualTo(row.ExpectedStructure)
            .Because($"row '{row.Id}' structure");
        await Assert
            .That(displayed.Text)
            .IsEqualTo(row.ExpectedText)
            .Because($"row '{row.Id}' text");
    }

    [Test]
    public async Task The_us_volume_rows_are_loaded()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(183);
    }

    [Test]
    public async Task The_default_tolerance_is_five_percent_and_the_strict_one_is_three_percent()
    {
        await Assert.That(DisplayTolerance.Default).IsEqualTo(new Rational(5, 100));
        await Assert.That(DisplayTolerance.Strict).IsEqualTo(new Rational(3, 100));
    }

    [Test]
    public async Task Displaying_without_a_tolerance_uses_the_default()
    {
        var quantity = Quantity.Exact(new Rational(18, 25), Unit.Cup);

        await Assert.That(UsVolumeDisplay.Display(quantity).Text).IsEqualTo("¾ cup");
    }

    [Test]
    public async Task Displaying_does_not_change_the_stored_quantity()
    {
        var quantity = Quantity.Exact(new Rational(18, 25), Unit.Cup);

        _ = UsVolumeDisplay.Display(quantity);

        await Assert.That(quantity).IsEqualTo(Quantity.Exact(new Rational(18, 25), Unit.Cup));
    }

    [Test]
    public async Task A_quantity_that_is_not_a_us_volume_is_refused()
    {
        await Assert
            .That(() => UsVolumeDisplay.Display(Quantity.Exact(2, Unit.Pound)))
            .Throws<ArgumentException>();
        await Assert
            .That(() => UsVolumeDisplay.Display(Quantity.Exact(250, Unit.Milliliter)))
            .Throws<ArgumentException>();
        await Assert
            .That(() => UsVolumeDisplay.Display(Quantity.Exact(3)))
            .Throws<ArgumentException>();
    }
}
