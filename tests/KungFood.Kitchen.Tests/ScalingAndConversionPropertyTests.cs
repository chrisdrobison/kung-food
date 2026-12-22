using CsCheck;
using static KungFood.Kitchen.Tests.DisplayReading;

namespace KungFood.Kitchen.Tests;

public class ScalingAndConversionPropertyTests
{
    private static Gen<(DisplayCase Scenario, Rational Second)> TwoFactors =>
        Gen.Select(
            KitchenGenerators.GenerateScenarios(toTaste: true),
            KitchenGenerators.Factors,
            (s, b) => (s, b)
        );

    private static string Show(DisplayedQuantity shown) =>
        $"{DisplayFixtures.Describe(shown)} | {shown.Text}";

    [Test]
    public void Scaling_by_a_then_b_is_exactly_scaling_by_a_times_b_and_displays_the_same()
    {
        TwoFactors.AssertHolds(t =>
        {
            var (s, b) = t;
            var stepwise = s.Quantity.Scale(s.Factor).Scale(b);
            var once = s.Quantity.Scale(s.Factor * b);
            if (stepwise != once)
            {
                return $"stored amounts differ: {DisplayCase.Describe(stepwise)} against {DisplayCase.Describe(once)}";
            }
            var first = QuantityDisplay.Display(stepwise, s.View, s.Tolerance);
            var second = QuantityDisplay.Display(once, s.View, s.Tolerance);
            return Show(first) == Show(second)
                ? null
                : $"displays differ: {Show(first)} against {Show(second)}";
        });
    }

    [Test]
    public void Scaling_by_one_changes_nothing()
    {
        KitchenGenerators
            .GenerateScenarios(toTaste: true)
            .AssertHolds(s =>
            {
                var same = s.Quantity.Scale(Rational.One);
                var unchanged =
                    same == s.Quantity
                    && Show(QuantityDisplay.Display(same, s.View, s.Tolerance))
                        == Show(QuantityDisplay.Display(s.Quantity, s.View, s.Tolerance));
                return unchanged ? null : "scaling by 1 changed the quantity or its display";
            });
    }

    [Test]
    public void Scaling_by_zero_shows_zero_at_every_end()
    {
        KitchenGenerators
            .GenerateScenarios()
            .AssertHolds(s =>
            {
                var emptied = s.Quantity.Scale(Rational.Zero);
                var shown = QuantityDisplay.Display(emptied, s.View, s.Tolerance);
                var unit = emptied.Unit is null ? null : GetViewUnit(emptied.Dimension, s.View);
                return IsZero(shown.Low!, unit)
                    ?? (shown.High is { } high ? IsZero(high, unit) : null);
            });
    }

    [Test]
    public void Scaling_never_changes_to_taste_and_never_changes_the_kind_or_unit()
    {
        KitchenGenerators
            .GenerateScenarios(toTaste: true)
            .AssertHolds(s =>
            {
                var scaled = s.Scaled;
                return
                    scaled.Kind == s.Quantity.Kind
                    && scaled.Unit == s.Quantity.Unit
                    && (s.Quantity.Kind != QuantityKind.ToTaste || scaled == s.Quantity)
                    ? null
                    : "scaling changed the kind, the unit or a to-taste quantity";
            });
    }

    [Test]
    public void Converting_to_another_unit_of_the_same_dimension_and_back_gives_the_original_exactly()
    {
        KitchenGenerators
            .GenerateConversionCases()
            .AssertHolds(c =>
            {
                var there = c.Quantity.ConvertTo(c.Target);
                var back = there.ConvertTo(c.Quantity.Unit!);
                return back == c.Quantity && there.Unit == c.Target && there.Kind == c.Quantity.Kind
                    ? null
                    : $"came back as {DisplayCase.Describe(back)}";
            });
    }

    [Test]
    public void Converting_keeps_the_exact_amount_in_the_base_unit()
    {
        KitchenGenerators
            .GenerateConversionCases()
            .AssertHolds(c =>
            {
                var there = c.Quantity.ConvertTo(c.Target);
                var sameLow = there.Lo * c.Target.ToBase == c.Quantity.Lo * c.Quantity.Unit!.ToBase;
                var sameHigh =
                    (there.Hi * c.Target.ToBase) == (c.Quantity.Hi * c.Quantity.Unit!.ToBase);
                return sameLow && sameHigh ? null : "the amount in mL or g changed";
            });
    }

    [Test]
    public void The_unit_a_quantity_was_written_in_never_changes_how_it_is_shown()
    {
        Gen.Select(
                KitchenGenerators.GenerateConversionCases(),
                KitchenGenerators.Views,
                KitchenGenerators.Tolerances,
                (c, v, t) => (c, v, t)
            )
            .AssertHolds(x =>
            {
                var (c, view, tolerance) = x;
                var original = Show(QuantityDisplay.Display(c.Quantity, view, tolerance));
                var converted = Show(
                    QuantityDisplay.Display(c.Quantity.ConvertTo(c.Target), view, tolerance)
                );
                return original == converted
                    ? null
                    : $"shows {original} but written in {c.Target.Code} shows {converted}";
            });
    }
}
