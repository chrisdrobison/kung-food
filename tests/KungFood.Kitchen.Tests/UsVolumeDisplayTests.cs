namespace KungFood.Kitchen.Tests;

public class UsVolumeDisplayTests
{
    public static IEnumerable<FixtureRow> Rows() => KitchenFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task Every_fixture_row_displays_as_the_golden_table_says(FixtureRow row)
    {
        var displayed = UsVolumeDisplay.Display(row.Input.Scale(row.Scale), row.Tolerance);

        await Assert.That(KitchenFixtures.Describe(displayed)).IsEqualTo(row.ExpectedStructure).Because($"row '{row.Id}' structure");
        await Assert.That(displayed.Text).IsEqualTo(row.ExpectedText).Because($"row '{row.Id}' text");
    }

    [Test]
    public async Task No_scaled_kitchen_volume_text_contains_a_decimal_point()
    {
        await Assert.That(KitchenFixtures.Rows).IsNotEmpty();
        foreach (var row in KitchenFixtures.Rows)
        {
            var text = UsVolumeDisplay.Display(row.Input.Scale(row.Scale), row.Tolerance).Text;

            await Assert.That(text.Contains('.')).IsFalse().Because($"row '{row.Id}' displayed '{text}'");
        }
    }

    [Test]
    public async Task A_display_never_has_more_than_two_terms()
    {
        foreach (var row in KitchenFixtures.Rows)
        {
            var displayed = UsVolumeDisplay.Display(row.Input.Scale(row.Scale), row.Tolerance);

            await Assert.That(displayed.Low?.Terms.Count ?? 0).IsLessThanOrEqualTo(2).Because($"row '{row.Id}'");
            await Assert.That(displayed.High?.Terms.Count ?? 0).IsLessThanOrEqualTo(2).Because($"row '{row.Id}'");
        }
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
        await Assert.That(() => UsVolumeDisplay.Display(Quantity.Exact(2, Unit.Pound))).Throws<ArgumentException>();
        await Assert.That(() => UsVolumeDisplay.Display(Quantity.Exact(250, Unit.Milliliter))).Throws<ArgumentException>();
        await Assert.That(() => UsVolumeDisplay.Display(Quantity.Exact(3))).Throws<ArgumentException>();
    }
}
