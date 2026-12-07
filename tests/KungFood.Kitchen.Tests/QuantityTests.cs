namespace KungFood.Kitchen.Tests;

public class QuantityTests
{
    private static readonly Unit Cup = Unit.Cup;
    private static readonly Unit Tablespoon = Unit.Tablespoon;
    private static readonly Unit Pound = Unit.Pound;

    [Test]
    public async Task One_third_of_a_cup_multiplied_by_three_is_exactly_one_cup()
    {
        var scaled = Quantity.Exact(new Rational(1, 3), Cup).Scale(3);

        await Assert.That(scaled).IsEqualTo(Quantity.Exact(1, Cup));
    }

    [Test]
    public async Task A_range_of_two_to_three_tablespoons_doubled_is_four_to_six_tablespoons()
    {
        var scaled = Quantity.Range(2, 3, Tablespoon).Scale(2);

        await Assert.That(scaled).IsEqualTo(Quantity.Range(4, 6, Tablespoon));
    }

    [Test]
    public async Task A_to_taste_quantity_is_unchanged_by_scaling()
    {
        var scaled = Quantity.ToTaste().Scale(new Rational(7, 3));

        await Assert.That(scaled).IsEqualTo(Quantity.ToTaste());
    }

    [Test]
    public async Task An_approximate_quantity_stays_approximate_when_scaled()
    {
        var scaled = Quantity.Approximate(new Rational(3, 2), Pound).Scale(2);

        await Assert.That(scaled.Kind).IsEqualTo(QuantityKind.Approximate);
        await Assert.That(scaled).IsEqualTo(Quantity.Approximate(3, Pound));
    }

    [Test]
    public async Task Scaling_keeps_the_unit_and_dimension()
    {
        var scaled = Quantity.Exact(2, Pound).Scale(new Rational(1, 2));

        await Assert.That(scaled.Unit).IsEqualTo(Pound);
        await Assert.That(scaled.Dimension).IsEqualTo(Dimension.Mass);
    }

    [Test]
    public async Task Scaling_by_a_fraction_stays_exact()
    {
        var scaled = Quantity.Exact(new Rational(3, 4), Cup).Scale(new Rational(1, 2));

        await Assert.That(scaled).IsEqualTo(Quantity.Exact(new Rational(3, 8), Cup));
    }

    [Test]
    public async Task Scaling_by_a_factor_and_then_another_equals_scaling_by_their_product()
    {
        var quantity = Quantity.Range(new Rational(1, 3), new Rational(5, 7), Cup);
        var a = new Rational(3, 2);
        var b = new Rational(7, 5);

        await Assert.That(quantity.Scale(a).Scale(b)).IsEqualTo(quantity.Scale(a * b));
    }

    [Test]
    public async Task The_multiplication_operator_scales()
    {
        await Assert.That(Quantity.Exact(2, Cup) * 3).IsEqualTo(Quantity.Exact(6, Cup));
    }

    [Test]
    public async Task Scaling_a_range_keeps_the_low_end_at_or_below_the_high_end()
    {
        var scaled = Quantity.Range(2, 3, Tablespoon).Scale(new Rational(1, 7));

        await Assert.That(scaled.Lo).IsLessThanOrEqualTo(scaled.Hi!.Value);
    }

    [Test]
    public async Task Scaling_by_zero_gives_zero()
    {
        await Assert.That(Quantity.Exact(2, Cup).Scale(0)).IsEqualTo(Quantity.Exact(0, Cup));
    }

    [Test]
    public async Task Scaling_by_a_negative_factor_is_refused()
    {
        await Assert
            .That(() => Quantity.Exact(2, Cup).Scale(-1))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Quantities_with_the_same_kind_amount_and_unit_are_equal()
    {
        await Assert
            .That(Quantity.Exact(new Rational(2, 4), Cup))
            .IsEqualTo(Quantity.Exact(new Rational(1, 2), Cup));
    }

    [Test]
    public async Task Quantities_differing_in_kind_amount_or_unit_are_not_equal()
    {
        var exact = Quantity.Exact(2, Cup);

        await Assert.That(exact).IsNotEqualTo(Quantity.Approximate(2, Cup));
        await Assert.That(exact).IsNotEqualTo(Quantity.Exact(3, Cup));
        await Assert.That(exact).IsNotEqualTo(Quantity.Exact(2, Tablespoon));
    }

    [Test]
    public async Task A_negative_amount_cannot_be_constructed()
    {
        await Assert.That(() => Quantity.Exact(-1, Cup)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => Quantity.Range(-1, 2, Cup)).Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => Quantity.Approximate(-1, Cup))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task A_range_whose_low_end_exceeds_its_high_end_cannot_be_constructed()
    {
        await Assert.That(() => Quantity.Range(3, 2, Tablespoon)).Throws<ArgumentException>();
    }

    [Test]
    public async Task A_quantity_without_a_unit_is_a_count()
    {
        var eggs = Quantity.Exact(3);

        await Assert.That(eggs.Unit).IsNull();
        await Assert.That(eggs.Dimension).IsEqualTo(Dimension.Count);
        await Assert.That(eggs.Scale(2)).IsEqualTo(Quantity.Exact(6));
    }

    [Test]
    public async Task A_quantity_reports_its_kind_amount_and_unit()
    {
        var range = Quantity.Range(2, 3, Tablespoon);

        await Assert.That(range.Kind).IsEqualTo(QuantityKind.Range);
        await Assert.That(range.Lo).IsEqualTo(new Rational(2));
        await Assert.That(range.Hi).IsEqualTo(new Rational(3));
        await Assert.That(range.Unit).IsEqualTo(Tablespoon);
        await Assert.That(range.Dimension).IsEqualTo(Dimension.Volume);
    }
}
