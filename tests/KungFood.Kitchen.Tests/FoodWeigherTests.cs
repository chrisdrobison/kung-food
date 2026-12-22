namespace KungFood.Kitchen.Tests;

public class FoodWeigherTests
{
    public static IEnumerable<WeightFixtureRow> GetRows() => WeightFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_weighs_as_the_golden_table_says(WeightFixtureRow row)
    {
        var weight = FoodWeigher.Weigh(row.Quantity, row.Text, row.Merged, row.Unsized);
        var compared =
            weight is not null && row.Expected is { Basis: null }
                ? weight with
                {
                    Basis = null,
                    Source = WeightSource.Usda,
                }
                : weight;

        await Assert.That(compared).IsEqualTo(row.Expected).Because($"row '{row.Id}'");
    }

    [Test]
    public async Task The_golden_table_has_its_rows()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(60);
    }

    [Test]
    public async Task The_golden_table_gives_a_weight_and_no_weight_both()
    {
        await Assert.That(GetRows().Count(r => r.Expected is null)).IsGreaterThan(10);
        await Assert
            .That(GetRows().Count(r => r.Expected is { Estimated: true }))
            .IsGreaterThan(30);
        await Assert
            .That(GetRows().Count(r => r.Expected is { GramsTo: not null }))
            .IsGreaterThan(2);
    }

    [Test]
    public async Task Doubling_the_amount_doubles_the_weight_in_every_row_that_has_one()
    {
        foreach (var row in GetRows().Where(r => r.Expected is not null))
        {
            var doubled = FoodWeigher.Weigh(
                row.Quantity!.Scale(2),
                row.Text,
                row.Merged,
                row.Unsized
            );

            await Assert.That(doubled).IsNotNull().Because($"row '{row.Id}'");
            await Assert
                .That(doubled!.Grams)
                .IsEqualTo(row.Expected!.Grams * 2)
                .Because($"row '{row.Id}'");
            await Assert
                .That(doubled.GramsTo)
                .IsEqualTo(row.Expected.GramsTo is { } to ? to * 2 : null)
                .Because($"row '{row.Id}'");
        }
    }

    [Test]
    public async Task A_row_that_has_no_weight_still_has_none_when_doubled()
    {
        foreach (var row in GetRows().Where(r => r.Expected is null && r.Quantity is not null))
        {
            var doubled = FoodWeigher.Weigh(
                row.Quantity!.Scale(2),
                row.Text,
                row.Merged,
                row.Unsized
            );

            await Assert.That(doubled).IsNull().Because($"row '{row.Id}'");
        }
    }

    [Test]
    public async Task A_volume_in_any_unit_gives_the_same_weight_when_it_is_the_same_volume()
    {
        var portions = new[] { new WeightPortion("cup", null, Rational.One, new Rational(125)) };
        var eightFluidOunces = Quantity.Exact(8, Unit.FluidOunce);
        var sixteenTablespoons = Quantity.Exact(16, Unit.Tablespoon);
        var cup = Quantity.Exact(1, Unit.Cup);

        var viaFluidOunces = FoodWeigher.Weigh(eightFluidOunces, "8 fl oz flour", portions);
        var viaTablespoons = FoodWeigher.Weigh(sixteenTablespoons, "16 tbsp flour", portions);
        var viaCup = FoodWeigher.Weigh(cup, "1 cup flour", portions);

        await Assert.That(viaFluidOunces).IsEqualTo(viaCup);
        await Assert.That(viaTablespoons).IsEqualTo(viaCup);
    }

    [Test]
    public async Task A_portion_without_a_positive_amount_or_weight_is_never_used()
    {
        var portions = new[]
        {
            new WeightPortion("cup", null, Rational.Zero, new Rational(125)),
            new WeightPortion("tbsp", null, Rational.One, Rational.Zero),
        };

        var weight = FoodWeigher.Weigh(Quantity.Exact(1, Unit.Cup), "1 cup flour", portions);

        await Assert.That(weight).IsNull();
    }
}
