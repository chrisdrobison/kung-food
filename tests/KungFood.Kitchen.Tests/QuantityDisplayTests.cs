namespace KungFood.Kitchen.Tests;

public class QuantityDisplayTests
{
    public static IEnumerable<DisplayFixtureRow> GetRows() => DisplayFixtures.Rows;

    private static DisplayedQuantity Show(DisplayFixtureRow row) =>
        QuantityDisplay.Display(row.Input.Scale(row.Scale), row.View, row.Tolerance);

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_fixture_row_displays_as_the_golden_table_says(DisplayFixtureRow row)
    {
        var displayed = Show(row);

        await Assert
            .That(DisplayFixtures.Describe(displayed))
            .IsEqualTo(row.ExpectedStructure)
            .Because($"row '{row.Id}' structure");
        await Assert
            .That(displayed.Render(row.Names))
            .IsEqualTo(row.ExpectedText)
            .Because($"row '{row.Id}' text");
    }

    [Test]
    public async Task Only_litres_and_kilograms_ever_print_a_decimal_point()
    {
        await Assert.That(DisplayFixtures.Rows).IsNotEmpty();
        foreach (var row in DisplayFixtures.Rows)
        {
            var displayed = Show(row);
            var text = displayed.Render(row.Names);
            var decimalUnits = new[] { displayed.Low, displayed.High }
                .SelectMany(a => a?.Terms ?? [])
                .Any(t =>
                    (t.Unit == Unit.Liter || t.Unit == Unit.Kilogram) && !t.Amount.Denominator.IsOne
                );

            await Assert
                .That(text.Contains('.'))
                .IsEqualTo(decimalUnits)
                .Because($"row '{row.Id}' displayed '{text}'");
        }
    }

    [Test]
    public async Task A_display_never_has_more_than_two_terms()
    {
        foreach (var row in DisplayFixtures.Rows)
        {
            var displayed = Show(row);

            await Assert
                .That(displayed.Low?.Terms.Count ?? 0)
                .IsLessThanOrEqualTo(2)
                .Because($"row '{row.Id}'");
            await Assert
                .That(displayed.High?.Terms.Count ?? 0)
                .IsLessThanOrEqualTo(2)
                .Because($"row '{row.Id}'");
        }
    }

    [Test]
    public async Task Names_never_change_the_structured_result()
    {
        var named = QuantityDisplay.Display(
            Quantity.Exact(4).Scale(new Rational(1, 3)),
            UnitSystem.Us
        );

        await Assert
            .That(DisplayFixtures.Describe(named))
            .IsEqualTo("Exact low=[Measure/rounded/3/2] high=[]");
        await Assert.That(named.Text).IsEqualTo("1½");
        await Assert.That(named.Render(new CountNames("clove", "cloves"))).IsEqualTo("1½ cloves");
    }

    [Test]
    public async Task Names_are_ignored_for_quantities_that_are_not_counts()
    {
        var displayed = QuantityDisplay.Display(
            Quantity.Exact(250, Unit.Milliliter),
            UnitSystem.Metric
        );

        await Assert.That(displayed.Render(new CountNames("clove", "cloves"))).IsEqualTo("250 mL");
    }

    [Test]
    public async Task Displaying_without_a_tolerance_uses_the_default()
    {
        var quantity = Quantity.Exact(new Rational(18, 25), Unit.Cup);

        await Assert.That(QuantityDisplay.Display(quantity, UnitSystem.Us).Text).IsEqualTo("¾ cup");
    }

    [Test]
    public async Task Displaying_in_another_view_does_not_change_the_stored_quantity()
    {
        var quantity = Quantity.Exact(new Rational(3, 2), Unit.Cup);

        _ = QuantityDisplay.Display(quantity, UnitSystem.Metric);

        await Assert.That(quantity).IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Cup));
    }

    [Test]
    public async Task A_negative_tolerance_is_refused()
    {
        await Assert
            .That(() =>
                QuantityDisplay.Display(
                    Quantity.Exact(1, Unit.Cup),
                    UnitSystem.Us,
                    new Rational(-1, 20)
                )
            )
            .Throws<ArgumentOutOfRangeException>();
    }
}
