using CsCheck;
using static KungFood.Kitchen.Tests.DisplayReading;

namespace KungFood.Kitchen.Tests;

/// <summary>The form of every display, whatever the amount: term count, order, units, decimals, and agreement with the text.</summary>
public class DisplayShapePropertyTests
{
    private static Gen<DisplayCase> Anything => KitchenGenerators.GenerateScenarios(toTaste: true);

    [Test]
    public void Showing_any_amount_in_any_view_never_throws_and_is_repeatable()
    {
        Anything.AssertHolds(s =>
        {
            var first = s.Shown;
            var second = s.Shown;
            return
                DisplayFixtures.Describe(first) == DisplayFixtures.Describe(second)
                && first.Text == second.Text
                ? null
                : "showing the same quantity twice gave two results";
        });
    }

    [Test]
    public void A_display_has_at_most_two_terms_with_no_zero_term_unless_the_amount_is_zero()
    {
        Anything.AssertHolds(s =>
            ListEnds(s)
                .Select(end =>
                    end.Shown switch
                    {
                        { Form: DisplayForm.Pinch } => end.Shown.Terms.Count == 0
                        && !end.Shown.IsExact
                        && end.Exact.Sign > 0
                            ? null
                            : "a pinch has no terms",
                        { Terms.Count: 1 or 2 } when end.Exact.Sign == 0 => end.Shown.Terms
                            is [{ Amount.Sign: 0 }]
                            ? null
                            : "zero shows as one zero term",
                        { Terms.Count: 1 or 2 } => end.Shown.Terms.All(t => t.Amount.Sign > 0)
                            ? null
                            : "a term is zero for a nonzero amount",
                        _ => $"{end.Shown.Terms.Count} terms",
                    }
                )
                .FirstOrDefault(message => message is not null)
        );
    }

    [Test]
    public void Terms_use_the_units_of_the_view_largest_first()
    {
        Anything.AssertHolds(s =>
        {
            var allowed = AllowedUnits(s);
            return ListEnds(s)
                .Select(end =>
                {
                    var units = end.Shown.Terms.Select(t => t.Unit).ToList();
                    if (units.Any(u => !allowed.Contains(u)))
                    {
                        return $"unit outside {string.Join(", ", allowed.Select(u => u?.Code ?? "count"))}";
                    }
                    var descending = units
                        .Zip(units.Skip(1))
                        .All(p => p.First!.ToBase > p.Second!.ToBase);
                    return descending ? null : "terms are not in descending unit order";
                })
                .FirstOrDefault(message => message is not null);
        });
    }

    [Test]
    public void The_text_reads_back_as_exactly_the_structured_terms()
    {
        Anything.AssertHolds(s => TextDisagreement(s.Shown));
    }

    [Test]
    public void Only_litres_and_kilograms_ever_print_a_decimal_point_and_only_when_not_whole()
    {
        Anything.AssertHolds(s =>
        {
            var shown = s.Shown;
            var decimalUnits = new[] { shown.Low, shown.High }
                .SelectMany(a => a?.Terms ?? [])
                .Any(t =>
                    (t.Unit == Unit.Liter || t.Unit == Unit.Kilogram) && !t.Amount.Denominator.IsOne
                );
            return shown.Text.Contains('.') == decimalUnits
                ? null
                : $"'{shown.Text}' and the terms disagree about a decimal point";
        });
    }

    [Test]
    public void Counts_never_print_a_decimal_point_with_or_without_a_noun()
    {
        KitchenGenerators
            .GenerateScenarios(u => u is null)
            .AssertHolds(s =>
            {
                var text = s.Shown.Render(new CountNames("clove", "cloves"));
                return text.Contains('.') ? $"'{text}' has a decimal point" : null;
            });
    }

    private static List<(Rational Exact, DisplayAmount Shown)> ListEnds(DisplayCase s) =>
        s.Shown.Low is null ? [] : [.. DisplayReading.ListEnds(s.Scaled, s.Shown, s.View)];

    private static Unit?[] AllowedUnits(DisplayCase s) =>
        (s.Scaled.Dimension, s.View) switch
        {
            (Dimension.Volume, UnitSystem.Us) => [Unit.Cup, Unit.Tablespoon, Unit.Teaspoon],
            (Dimension.Volume, _) => [Unit.Liter, Unit.Milliliter, Unit.Teaspoon],
            (Dimension.Mass, UnitSystem.Us) => [Unit.Pound, Unit.Ounce],
            (Dimension.Mass, _) => [Unit.Kilogram, Unit.Gram],
            _ => [null],
        };
}
