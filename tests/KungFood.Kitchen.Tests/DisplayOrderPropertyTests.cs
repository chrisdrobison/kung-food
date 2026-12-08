using CsCheck;
using static KungFood.Kitchen.Tests.DisplayReading;

namespace KungFood.Kitchen.Tests;

/// <summary>Larger amounts never show smaller, ranges stay ordered, and showing a shown value again changes nothing.</summary>
public class DisplayOrderPropertyTests
{
    private static string? NotSmaller(OrderedPair pair)
    {
        var low = QuantityDisplay.Display(pair.Lower, pair.View, pair.Tolerance).Low!;
        var high = QuantityDisplay.Display(pair.Upper, pair.View, pair.Tolerance).Low!;
        var (lowValue, highValue) = (
            Value(low, pair.Lower, pair.View),
            Value(high, pair.Upper, pair.View)
        );
        return lowValue <= highValue
            ? null
            : $"the smaller amount shows {Terms(low)} which is more than {Terms(high)}";
    }

    [Test]
    public void A_larger_amount_never_shows_smaller_in_us_volumes()
    {
        KitchenGenerators
            .OrderedPairs(u => u?.Dimension == Dimension.Volume)
            .Where(p => p.View == UnitSystem.Us)
            .Holds(NotSmaller);
    }

    [Test]
    public void A_larger_amount_never_shows_smaller_in_metric_volumes_and_masses_and_counts()
    {
        KitchenGenerators
            .OrderedPairs(u => u is null || u.Dimension is Dimension.Volume or Dimension.Mass)
            .Where(p => p.View == UnitSystem.Metric || p.Lower.Unit is null)
            .Holds(NotSmaller);
    }

    [Test]
    public void A_larger_amount_never_shows_smaller_in_us_weights_except_around_a_third_of_a_pound()
    {
        KitchenGenerators
            .OrderedPairs(u => u?.Dimension == Dimension.Mass)
            .Where(p =>
                p.View == UnitSystem.Us
                && !IsExactThirdOfAPound(p.Lower)
                && !IsExactThirdOfAPound(p.Upper)
            )
            .Holds(NotSmaller);
    }

    [Test]
    public async Task An_exact_third_of_a_pound_shows_below_the_rounded_amount_of_a_slightly_smaller_weight()
    {
        var thirdOfAPound = Quantity.Exact(new Rational(16, 3), Unit.Ounce);
        var justUnder = Quantity.Exact(new Rational(21, 4), Unit.Ounce);

        var third = QuantityDisplay.Display(thirdOfAPound, UnitSystem.Us);
        var under = QuantityDisplay.Display(justUnder, UnitSystem.Us);

        await Assert.That(third.Text).IsEqualTo("⅓ lb");
        await Assert.That(under.Text).IsEqualTo("5½ oz");
    }

    [Test]
    public void A_range_never_shows_its_low_end_above_its_high_end_except_around_a_third_of_a_pound()
    {
        KitchenGenerators
            .OrderedPairs()
            .Where(p =>
                !(
                    p.Lower.Unit?.Dimension == Dimension.Mass
                    && p.View == UnitSystem.Us
                    && (IsExactThirdOfAPound(p.Lower) || IsExactThirdOfAPound(p.Upper))
                )
            )
            .Holds(p =>
            {
                var range = Quantity.Range(p.Lower.Lo, p.Upper.Lo, p.Lower.Unit);
                var shown = QuantityDisplay.Display(range, p.View, p.Tolerance);
                return Value(shown.Low!, range, p.View) <= Value(shown.High!, range, p.View)
                    ? null
                    : $"low shows {Terms(shown.Low!)} above high {Terms(shown.High!)}";
            });
    }

    [Test]
    public void Each_end_of_a_range_shows_as_it_would_alone()
    {
        KitchenGenerators
            .Scenarios()
            .Where(s => s.Quantity.Kind == QuantityKind.Range)
            .Holds(s =>
            {
                var scaled = s.Scaled;
                var shown = s.Shown;
                var low = QuantityDisplay
                    .Display(Quantity.Exact(scaled.Lo, scaled.Unit), s.View, s.Tolerance)
                    .Low!;
                var high = QuantityDisplay
                    .Display(Quantity.Exact(scaled.Hi!.Value, scaled.Unit), s.View, s.Tolerance)
                    .Low!;
                return Same(shown.Low!, low) && Same(shown.High!, high)
                    ? null
                    : "a range end shows differently from the same amount alone";
            });
    }

    [Test]
    public void Showing_a_shown_weight_or_count_again_gives_the_same_display()
    {
        KitchenGenerators
            .Scenarios(u => u?.Dimension != Dimension.Volume)
            .Holds(s => Reshown(s, _ => true));
    }

    [Test]
    public void Showing_a_shown_metric_volume_again_gives_the_same_display_unless_it_is_a_teaspoon_fallback()
    {
        KitchenGenerators
            .Scenarios(u => u?.Dimension == Dimension.Volume, UnitSystem.Metric)
            .Holds(s =>
                Reshown(s, shown =>
                    shown.Terms is not [{ Unit: var unit }]
                    || unit != Unit.Teaspoon
                    || IsOwnedUsVolumeMeasure(shown.Terms)
                )
            );
    }

    [Test]
    public void Showing_a_shown_single_owned_us_volume_measure_again_gives_the_same_display()
    {
        KitchenGenerators
            .Scenarios(u => u?.Dimension == Dimension.Volume, UnitSystem.Us)
            .Holds(s =>
                Reshown(s, shown => shown.Terms.Count == 1 && IsOwnedUsVolumeMeasure(shown.Terms))
            );
    }

    [Test]
    public async Task A_shown_us_compound_can_show_as_a_single_measure_when_shown_again()
    {
        var seventeenTeaspoons = Quantity.Exact(17, Unit.Teaspoon);

        var compound = QuantityDisplay.Display(seventeenTeaspoons, UnitSystem.Us);
        var again = QuantityDisplay.Display(
            Quantity.Exact(new Rational(33, 2), Unit.Teaspoon),
            UnitSystem.Us
        );

        await Assert.That(compound.Text).IsEqualTo("¼ cup + 1½ tbsp");
        await Assert.That(again.Text).IsEqualTo("⅓ cup");
    }

    private static string? Reshown(Scenario s, Func<DisplayAmount, bool> applies)
    {
        foreach (var (_, shown) in Ends(s.Scaled, s.Shown, s.View))
        {
            if (shown.Form == DisplayForm.Pinch || !applies(shown))
            {
                continue;
            }
            var again = QuantityDisplay.Display(Rebuild(shown), s.View, s.Tolerance).Low!;
            if (!Same(shown, again))
            {
                return $"{Terms(shown)} shows again as {Terms(again)}";
            }
        }
        return null;
    }

    private static bool IsExactThirdOfAPound(Quantity quantity)
    {
        var pounds = quantity.Lo * quantity.Unit!.ToBase / Unit.Pound.ToBase;
        return (pounds * 3).Denominator.IsOne && !(pounds * 4).Denominator.IsOne;
    }

    private static Quantity Rebuild(DisplayAmount shown)
    {
        var smallest = shown.Terms[^1].Unit;
        var amount = shown.Terms.Aggregate(Rational.Zero, (sum, t) =>
            sum + (smallest is null ? t.Amount : t.Amount * t.Unit!.ToBase / smallest.ToBase)
        );
        return Quantity.Exact(amount, smallest);
    }

    private static bool Same(DisplayAmount a, DisplayAmount b) =>
        a.Form == b.Form
        && a.Terms.Count == b.Terms.Count
        && a.Terms.Zip(b.Terms)
            .All(p => p.First.Amount == p.Second.Amount && p.First.Unit == p.Second.Unit);
}
