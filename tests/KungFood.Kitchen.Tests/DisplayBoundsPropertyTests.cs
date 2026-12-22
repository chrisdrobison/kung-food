using static KungFood.Kitchen.Tests.DisplayReading;

namespace KungFood.Kitchen.Tests;

/// <summary>How far a display may be from the exact amount, path by path. See "Invariants" in the measurement plan.</summary>
public class DisplayBoundsPropertyTests
{
    private static readonly Rational Eighth = new(1, 8);
    private static readonly Rational Half = new(1, 2);

    [Test]
    public void Us_volumes_are_within_tolerance_or_use_a_named_fallback_with_its_own_bound()
    {
        KitchenGenerators
            .GenerateScenarios(u => u?.Dimension == Dimension.Volume, UnitSystem.Us)
            .AssertHolds(s =>
                CheckEnds(s, (x, d, shown) => CheckUsVolume(x, d, shown, s.Tolerance))
            );
    }

    [Test]
    public void Metric_volumes_from_a_tablespoon_and_masses_are_within_half_a_step_of_the_band_the_exact_amount_is_in()
    {
        KitchenGenerators
            .GenerateScenarios(
                u => u?.Dimension is Dimension.Volume or Dimension.Mass,
                UnitSystem.Metric
            )
            .AssertHolds(s =>
            {
                var volume = s.Scaled.Dimension == Dimension.Volume;
                return CheckEnds(s, (x, d, shown) =>
                    CheckMetricVolume(x, d, shown, volume, s.Tolerance)
                );
            });
    }

    [Test]
    public void Us_weights_are_within_half_a_step_unless_they_are_a_quarter_or_third_of_a_pound()
    {
        KitchenGenerators
            .GenerateScenarios(u => u?.Dimension == Dimension.Mass, UnitSystem.Us)
            .AssertHolds(s => CheckEnds(s, CheckUsWeight));
    }

    [Test]
    public void Counts_are_within_a_quarter_of_a_half_and_never_zero_for_a_nonzero_amount()
    {
        KitchenGenerators
            .GenerateScenarios(u => u is null)
            .AssertHolds(s => CheckEnds(s, CheckCount));
    }

    [Test]
    public void Counts_ignore_the_view_and_tolerance()
    {
        KitchenGenerators
            .GenerateScenarios(u => u is null)
            .AssertHolds(s =>
            {
                var others = new[] { UnitSystem.Us, UnitSystem.Metric }
                    .SelectMany(view =>
                        new[] { DisplayTolerance.Default, DisplayTolerance.Strict }.Select(t =>
                            QuantityDisplay.Display(s.Scaled, view, t)
                        )
                    )
                    .Select(shown => $"{DisplayFixtures.Describe(shown)}|{shown.Text}");
                return others.Distinct().Count() == 1
                    ? null
                    : "counts show differently by view or tolerance";
            });
    }

    private static string? CheckEnds(
        DisplayCase scenario,
        Func<Rational, Rational, DisplayAmount, string?> check
    )
    {
        var scaled = scenario.Scaled;
        var shown = scenario.Shown;
        foreach (var (exact, amount) in ListEnds(scaled, shown, scenario.View))
        {
            var value = SumDisplayValue(amount, scaled, scenario.View);
            if (check(exact, value, amount) is { } message)
            {
                return $"{message} (exact {exact}, shows {DescribeTerms(amount)}, text '{shown.Text}')";
            }
        }
        return null;
    }

    internal static string? CheckUsVolume(
        Rational x,
        Rational d,
        DisplayAmount shown,
        Rational tolerance
    )
    {
        if (x.Sign == 0)
        {
            return IsZero(shown, Unit.Teaspoon);
        }
        if (shown.Form == DisplayForm.Pinch)
        {
            var nothingNearEighth = GetAbsoluteValue(Eighth - x) > tolerance * x;
            return x < Eighth && nothingNearEighth && !shown.IsExact
                ? null
                : "a pinch needs an amount under 1/8 tsp that is not within tolerance of 1/8 tsp";
        }
        if (shown.IsExact != (d == x))
        {
            return "the exact flag disagrees with the amounts";
        }
        var error = GetAbsoluteValue(d - x);
        var owned = IsOwnedUsVolumeMeasure(shown.Terms);
        if (owned && error <= tolerance * x)
        {
            return null;
        }
        if (x < 3)
        {
            var eighths =
                shown.Terms is [{ Unit: var unit, Amount: var amount }]
                && unit == Unit.Teaspoon
                && (amount * 8).Denominator.IsOne;
            return eighths && error <= new Rational(1, 16)
                ? null
                : "under 1 tbsp the result is a measure within tolerance or the nearest 1/8 tsp, within 1/16 tsp";
        }
        return owned && error <= new Rational(3, 2) && error <= x / 11
            ? null
            : "from 1 tbsp up the result is a measure within tolerance or the nearest measure, within 1 1/2 tsp and 1/11 of the amount";
    }

    private static string? CheckMetricVolume(
        Rational x,
        Rational d,
        DisplayAmount shown,
        bool volume,
        Rational tolerance
    )
    {
        if (volume && x.Sign > 0 && x < Unit.Tablespoon.ToBase)
        {
            var teaspoon = Unit.Teaspoon.ToBase;
            return shown.Terms.All(t => t.Unit == Unit.Teaspoon)
                ? CheckUsVolume(x / teaspoon, d / teaspoon, shown, tolerance)
                : "a volume under a tablespoon shows in teaspoons";
        }
        var small = volume ? Unit.Milliliter : Unit.Gram;
        if (x.Sign == 0)
        {
            return IsZero(shown, small);
        }
        var step = GetMetricStep(x, volume);
        if (shown.Form == DisplayForm.Pinch)
        {
            return x < Half && !shown.IsExact
                ? null
                : "a pinch needs an amount under half a millilitre or gram";
        }
        var large = volume ? Unit.Liter : Unit.Kilogram;
        var expectedUnit = d >= 1000 ? large : small;
        return
            shown.Terms is [{ Unit: var unit }]
            && unit == expectedUnit
            && GetAbsoluteValue(d - x) <= step / 2
            && (d / step).Denominator.IsOne
            && shown.IsExact == (d == x)
            ? null
            : $"expected one {expectedUnit.Code} term on a multiple of {step}, within {step / 2}";
    }

    private static Rational GetMetricStep(Rational x, bool volume) =>
        volume
            ? x <= 30
                ? 1
                : x <= 100
                    ? 5
                    : x <= 250
                        ? 10
                        : 25
            : x <= 10
                ? 1
                : x <= 100
                    ? 5
                    : x <= 500
                        ? 10
                        : 25;

    private static string? CheckUsWeight(Rational x, Rational d, DisplayAmount shown)
    {
        if (x.Sign == 0)
        {
            return IsZero(shown, Unit.Ounce);
        }
        if (shown.Form == DisplayForm.Pinch)
        {
            return x < Eighth && !shown.IsExact ? null : "a pinch needs an amount under 1/8 oz";
        }
        var pounds = x / 16;
        var onThePoundGrid = (pounds * 4).Denominator.IsOne || (pounds * 3).Denominator.IsOne;
        if (onThePoundGrid)
        {
            return
                d == x
                && shown.IsExact
                && shown.Terms is [{ Unit: var pound }]
                && pound == Unit.Pound
                ? null
                : "a quarter or third of a pound shows exactly, in pounds";
        }
        var step =
            x < 1 ? new Rational(1, 4)
            : x < 16 ? Half
            : 1;
        if (
            GetAbsoluteValue(d - x) > step / 2
            || !(d / step).Denominator.IsOne
            || shown.IsExact != (d == x)
        )
        {
            return $"expected a multiple of {step} within {step / 2}";
        }
        var shaped = shown.Terms switch
        {
            [{ Unit: var u, Amount: var a }] when u == Unit.Pound => (a * 4).Denominator.IsOne,
            [{ Unit: var u, Amount: var a }] when u == Unit.Ounce => a < 16,
            [{ Unit: var u1, Amount: var a1 }, { Unit: var u2, Amount: var a2 }]
                when u1 == Unit.Pound && u2 == Unit.Ounce => a1.Denominator.IsOne
                && a1.Sign > 0
                && a2.Sign > 0
                && a2 < 16,
            _ => false,
        };
        return shaped ? null : "weights show as pounds, ounces, or pounds plus ounces";
    }

    private static string? CheckCount(Rational x, Rational d, DisplayAmount shown)
    {
        if (x.Sign == 0)
        {
            return IsZero(shown, null);
        }
        var nearestHalf =
            x < new Rational(1, 4) ? d == Half : GetAbsoluteValue(d - x) <= new Rational(1, 4);
        return
            shown.Terms is [{ Unit: null }]
            && (d * 2).Denominator.IsOne
            && d.Sign > 0
            && nearestHalf
            && shown.IsExact == (d == x)
            ? null
            : "a count is the nearest half, a half when under a quarter, and never zero";
    }
}
