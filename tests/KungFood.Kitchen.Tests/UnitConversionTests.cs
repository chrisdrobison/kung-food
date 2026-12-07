namespace KungFood.Kitchen.Tests;

public class UnitConversionTests
{
    [Test]
    public async Task One_us_cup_is_exactly_sixteen_tablespoons()
    {
        var converted = Quantity.Exact(1, Unit.Cup).ConvertTo(Unit.Tablespoon);

        await Assert.That(converted).IsEqualTo(Quantity.Exact(16, Unit.Tablespoon));
    }

    [Test]
    public async Task Three_teaspoons_are_exactly_one_tablespoon()
    {
        var converted = Quantity.Exact(3, Unit.Teaspoon).ConvertTo(Unit.Tablespoon);

        await Assert.That(converted).IsEqualTo(Quantity.Exact(1, Unit.Tablespoon));
    }

    [Test]
    public async Task A_volume_cannot_be_converted_to_a_mass_without_a_density()
    {
        await Assert
            .That(() => Quantity.Exact(1, Unit.Cup).ConvertTo(Unit.Gram))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_mass_cannot_be_converted_to_a_volume()
    {
        await Assert
            .That(() => Quantity.Exact(1, Unit.Pound).ConvertTo(Unit.Cup))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_quantity_without_a_unit_cannot_be_converted()
    {
        await Assert
            .That(() => Quantity.Exact(3).ConvertTo(Unit.Cup))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_to_taste_quantity_cannot_be_converted()
    {
        await Assert
            .That(() => Quantity.ToTaste().ConvertTo(Unit.Cup))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task One_pound_is_exactly_sixteen_ounces()
    {
        var converted = Quantity.Exact(1, Unit.Pound).ConvertTo(Unit.Ounce);

        await Assert.That(converted).IsEqualTo(Quantity.Exact(16, Unit.Ounce));
    }

    [Test]
    public async Task One_pound_is_exactly_453_59237_grams()
    {
        var converted = Quantity.Exact(1, Unit.Pound).ConvertTo(Unit.Gram);

        await Assert
            .That(converted)
            .IsEqualTo(Quantity.Exact(new Rational(45359237, 100000), Unit.Gram));
    }

    [Test]
    public async Task One_kilogram_is_exactly_one_thousand_grams()
    {
        var converted = Quantity.Exact(1, Unit.Kilogram).ConvertTo(Unit.Gram);

        await Assert.That(converted).IsEqualTo(Quantity.Exact(1000, Unit.Gram));
    }

    [Test]
    public async Task One_us_cup_is_exactly_236_5882365_millilitres()
    {
        var converted = Quantity.Exact(1, Unit.Cup).ConvertTo(Unit.Milliliter);

        await Assert
            .That(converted)
            .IsEqualTo(Quantity.Exact(new Rational(2365882365, 10000000), Unit.Milliliter));
    }

    [Test]
    public async Task One_us_teaspoon_is_exactly_4_92892159375_millilitres()
    {
        var converted = Quantity.Exact(1, Unit.Teaspoon).ConvertTo(Unit.Milliliter);

        await Assert
            .That(converted)
            .IsEqualTo(Quantity.Exact(new Rational(492892159375, 100000000000), Unit.Milliliter));
    }

    [Test]
    public async Task One_us_gallon_is_exactly_231_cubic_inches()
    {
        var inch = new Rational(254, 100);

        var converted = Quantity.Exact(1, Unit.Gallon).ConvertTo(Unit.Milliliter);

        await Assert
            .That(converted)
            .IsEqualTo(Quantity.Exact(231 * inch * inch * inch, Unit.Milliliter));
    }

    [Test]
    public async Task The_us_volume_ladder_nests_exactly()
    {
        await Assert
            .That(Quantity.Exact(1, Unit.FluidOunce).ConvertTo(Unit.Tablespoon))
            .IsEqualTo(Quantity.Exact(2, Unit.Tablespoon));
        await Assert
            .That(Quantity.Exact(1, Unit.Pint).ConvertTo(Unit.Cup))
            .IsEqualTo(Quantity.Exact(2, Unit.Cup));
        await Assert
            .That(Quantity.Exact(1, Unit.Quart).ConvertTo(Unit.Pint))
            .IsEqualTo(Quantity.Exact(2, Unit.Pint));
        await Assert
            .That(Quantity.Exact(1, Unit.Gallon).ConvertTo(Unit.Quart))
            .IsEqualTo(Quantity.Exact(4, Unit.Quart));
    }

    [Test]
    public async Task One_litre_is_exactly_one_thousand_millilitres()
    {
        var converted = Quantity.Exact(1, Unit.Liter).ConvertTo(Unit.Milliliter);

        await Assert.That(converted).IsEqualTo(Quantity.Exact(1000, Unit.Milliliter));
    }

    [Test]
    public async Task The_us_cup_the_us_legal_cup_and_the_metric_cup_are_distinct()
    {
        var us = Quantity.Exact(1, Unit.Cup).ConvertTo(Unit.Milliliter);
        var legal = Quantity.Exact(1, Unit.UsLegalCup).ConvertTo(Unit.Milliliter);
        var metric = Quantity.Exact(1, Unit.MetricCup).ConvertTo(Unit.Milliliter);

        await Assert.That(legal).IsEqualTo(Quantity.Exact(240, Unit.Milliliter));
        await Assert.That(metric).IsEqualTo(Quantity.Exact(250, Unit.Milliliter));
        await Assert.That(us).IsNotEqualTo(legal);
        await Assert.That(us).IsNotEqualTo(metric);
        await Assert.That(Unit.Cup).IsNotEqualTo(Unit.UsLegalCup);
        await Assert.That(Unit.Cup).IsNotEqualTo(Unit.MetricCup);
    }

    [Test]
    public async Task Converting_to_millilitres_and_back_returns_exactly_the_original()
    {
        var original = Quantity.Exact(new Rational(7, 3), Unit.Cup);

        var roundTrip = original.ConvertTo(Unit.Milliliter).ConvertTo(Unit.Cup);

        await Assert.That(roundTrip).IsEqualTo(original);
    }

    [Test]
    public async Task A_range_converts_at_both_ends()
    {
        var converted = Quantity.Range(3, 6, Unit.Teaspoon).ConvertTo(Unit.Tablespoon);

        await Assert.That(converted).IsEqualTo(Quantity.Range(1, 2, Unit.Tablespoon));
    }

    [Test]
    public async Task An_approximate_quantity_stays_approximate_when_converted()
    {
        var converted = Quantity.Approximate(1, Unit.Cup).ConvertTo(Unit.Tablespoon);

        await Assert.That(converted).IsEqualTo(Quantity.Approximate(16, Unit.Tablespoon));
    }

    [Test]
    public async Task Converting_to_the_same_unit_changes_nothing()
    {
        var quantity = Quantity.Exact(new Rational(3, 4), Unit.Cup);

        await Assert.That(quantity.ConvertTo(Unit.Cup)).IsEqualTo(quantity);
    }

    [Test]
    public async Task A_converted_quantity_reports_the_new_unit_and_dimension()
    {
        var converted = Quantity.Exact(1, Unit.Pound).ConvertTo(Unit.Gram);

        await Assert.That(converted.Unit).IsEqualTo(Unit.Gram);
        await Assert.That(converted.Dimension).IsEqualTo(Dimension.Mass);
    }

    [Test]
    public async Task A_unit_is_found_by_its_code()
    {
        await Assert.That(Unit.Find("tbsp")).IsEqualTo(Unit.Tablespoon);
        await Assert.That(Unit.Find("lb")).IsEqualTo(Unit.Pound);
    }

    [Test]
    public async Task An_unknown_unit_code_is_not_found()
    {
        await Assert.That(Unit.Find("furlong")).IsNull();
    }

    [Test]
    public async Task Every_unit_has_a_unique_code_and_a_positive_factor()
    {
        await Assert
            .That(Unit.All.Select(u => u.Code).Distinct().Count())
            .IsEqualTo(Unit.All.Count);
        await Assert.That(Unit.All.All(u => u.ToBase.Sign > 0)).IsTrue();
        await Assert.That(Unit.All.All(u => Unit.Find(u.Code) == u)).IsTrue();
    }

    [Test]
    public async Task Every_unit_is_volume_or_mass()
    {
        await Assert
            .That(Unit.All.All(u => u.Dimension is Dimension.Volume or Dimension.Mass))
            .IsTrue();
    }
}
