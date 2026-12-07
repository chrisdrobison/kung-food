using static KungFood.Kitchen.Tests.DisplayReading;

namespace KungFood.Kitchen.Tests;

/// <summary>
/// Random cases rarely land exactly on a tolerance edge, so these sweep a fine grid and every edge of every
/// measure a kitchen owns, up to 3 cups.
/// </summary>
public class UsVolumeSweepTests
{
    private static readonly Rational[] Tolerances =
    [
        DisplayTolerance.Default,
        DisplayTolerance.Strict,
        Rational.Zero,
        new(1, 10),
    ];

    private static readonly Lazy<List<Rational>> Points = new(BuildPoints);

    private static List<Rational> BuildPoints()
    {
        var measures = new List<Rational>(OwnedTeaspoons);
        measures.AddRange(OwnedTablespoons.Select(t => t * 3));
        var cups = Enumerable
            .Range(1, 12)
            .Select(k => new Rational(k, 4))
            .Concat(Enumerable.Range(1, 9).Select(k => new Rational(k, 3)))
            .Distinct()
            .ToList();
        measures.AddRange(cups.Select(c => c * 48));
        measures.AddRange(cups.SelectMany(c => CompoundTablespoons.Select(t => c * 48 + t * 3)));
        measures.AddRange(
            CompoundLeadTablespoons.SelectMany(l => CompoundTeaspoons.Select(t => l * 3 + t))
        );

        var nudge = new Rational(1, 10000);
        var points = new HashSet<Rational>();
        foreach (var m in measures)
        {
            foreach (var tolerance in Tolerances.Where(t => t.Sign > 0))
            {
                foreach (
                    var edge in (Rational[])
                        [m / (Rational.One + tolerance), m / (Rational.One - tolerance)]
                )
                {
                    points.UnionWith([edge, edge - nudge, edge + nudge]);
                }
            }
            points.UnionWith([m, m - nudge, m + nudge]);
        }
        points.UnionWith(Enumerable.Range(0, 12 * 96 + 1).Select(i => new Rational(i, 96)));
        points.UnionWith(Enumerable.Range(0, 150 * 16 + 1).Select(i => new Rational(i, 16)));
        return [.. points.Where(p => p.Sign >= 0).Order()];
    }

    [Test]
    public void Us_volumes_keep_their_bounds_on_a_fine_grid_and_at_every_tolerance_edge()
    {
        foreach (var tolerance in Tolerances)
        {
            foreach (var x in Points.Value)
            {
                var quantity = Quantity.Exact(x, Unit.Teaspoon);
                var shown = QuantityDisplay.Display(quantity, UnitSystem.Us, tolerance).Low!;
                var message = DisplayBoundsPropertyTests.UsVolume(
                    x,
                    Value(shown, quantity, UnitSystem.Us),
                    shown,
                    tolerance
                );
                if (message is not null)
                {
                    throw new PropertyViolationException(
                        $"{message}: {x} tsp at tolerance {tolerance} shows {Terms(shown)}"
                    );
                }
            }
        }
    }

    [Test]
    public void Us_volumes_never_show_smaller_as_the_amount_grows_across_the_same_grid()
    {
        foreach (var tolerance in Tolerances)
        {
            var previousValue = Rational.Zero;
            var previousX = Rational.Zero;
            foreach (var x in Points.Value)
            {
                var quantity = Quantity.Exact(x, Unit.Teaspoon);
                var value = Value(
                    QuantityDisplay.Display(quantity, UnitSystem.Us, tolerance).Low!,
                    quantity,
                    UnitSystem.Us
                );
                if (value < previousValue)
                {
                    throw new PropertyViolationException(
                        $"{previousX} tsp shows {previousValue} tsp but the larger {x} tsp shows {value} tsp at tolerance {tolerance}"
                    );
                }
                (previousValue, previousX) = (value, x);
            }
        }
    }
}
