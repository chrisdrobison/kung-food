using KungFood.Domain.CookLog;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.CookLog;

public class CookLogScales
{
    [Test]
    public async Task A_scale_with_neither_part_is_one()
    {
        await Assert.That(CookLogRules.ParseScale(null, null)).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_scale_is_the_exact_fraction_in_lowest_terms()
    {
        await Assert.That(CookLogRules.ParseScale(2, 6)).IsEqualTo(new Rational(1, 3));
        await Assert.That(CookLogRules.ParseScale(3, 2)).IsEqualTo(new Rational(3, 2));
        await Assert
            .That(CookLogRules.ParseScale(CookLogRules.ScalePartMax, 1))
            .IsEqualTo(new Rational(CookLogRules.ScalePartMax));
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(1L, 0L)]
    [Arguments(-1L, 2L)]
    [Arguments(1L, null)]
    [Arguments(null, 2L)]
    [Arguments(1_000_001L, 1L)]
    [Arguments(1L, 1_000_001L)]
    public async Task A_scale_that_is_not_an_exact_fraction_above_zero_within_range_is_none(
        long? numerator,
        long? denominator
    )
    {
        await Assert.That(CookLogRules.ParseScale(numerator, denominator)).IsNull();
    }
}
