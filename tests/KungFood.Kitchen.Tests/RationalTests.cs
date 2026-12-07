namespace KungFood.Kitchen.Tests;

public class RationalTests
{
    [Test]
    public async Task One_third_times_three_is_exactly_one()
    {
        var third = new Rational(1, 3);

        await Assert.That(third * 3).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Equal_values_are_equal_however_they_are_written()
    {
        await Assert.That(new Rational(2, 6)).IsEqualTo(new Rational(1, 3));
        await Assert.That(new Rational(-1, -3)).IsEqualTo(new Rational(1, 3));
        await Assert.That(new Rational(1, -3)).IsEqualTo(new Rational(-1, 3));
    }

    [Test]
    public async Task Adding_thirds_and_sixths_is_exact()
    {
        await Assert.That(new Rational(1, 3) + new Rational(1, 6)).IsEqualTo(new Rational(1, 2));
    }

    [Test]
    public async Task Subtracting_and_dividing_are_exact()
    {
        await Assert.That(Rational.One - new Rational(1, 3)).IsEqualTo(new Rational(2, 3));
        await Assert.That(new Rational(1, 2) / new Rational(3, 4)).IsEqualTo(new Rational(2, 3));
    }

    [Test]
    public async Task Rationals_order_by_value()
    {
        await Assert.That(new Rational(1, 3)).IsLessThan(new Rational(1, 2));
        await Assert.That(new Rational(-1, 2)).IsLessThan(Rational.Zero);
    }

    [Test]
    public async Task The_default_value_is_zero()
    {
        await Assert.That(default(Rational)).IsEqualTo(Rational.Zero);
    }

    [Test]
    public async Task A_zero_denominator_cannot_be_constructed()
    {
        await Assert.That(() => new Rational(1, 0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Dividing_by_zero_is_refused()
    {
        await Assert.That(() => Rational.One / Rational.Zero).Throws<DivideByZeroException>();
    }

    [Test]
    public async Task A_rational_prints_as_a_fraction()
    {
        await Assert.That(new Rational(2, 6).ToString()).IsEqualTo("1/3");
        await Assert.That(new Rational(4, 2).ToString()).IsEqualTo("2");
    }
}
