using System.Numerics;

namespace KungFood.Kitchen;

/// <summary>Display rounding for US customary volumes. All arithmetic is exact, in teaspoons.</summary>
public static class UsVolumeDisplay
{
    private static readonly Rational Eighth = new(1, 8);
    private static readonly Rational Tablespoon = 3;
    private static readonly Rational Cup = 48;

    private static readonly Rational[] TeaspoonMeasures =
    [
        new(1, 8),
        new(1, 4),
        new(1, 2),
        new(3, 4),
        1,
        new(3, 2),
        2,
        new(5, 2),
    ];

    private static readonly Rational[] TablespoonMeasures = [1, new(3, 2), 2, 3];

    private static readonly Rational[] CompoundTablespoons = [new(1, 2), 1, new(3, 2), 2, 3];

    private static readonly Rational[] CompoundTeaspoons =
    [
        new(1, 8),
        new(1, 4),
        new(1, 2),
        new(3, 4),
        1,
        new(3, 2),
        2,
    ];

    private static readonly int[] CupDenominators = [3, 4];

    public static DisplayedQuantity Display(Quantity quantity) =>
        Display(quantity, DisplayTolerance.Default);

    public static DisplayedQuantity Display(Quantity quantity, Rational tolerance)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance.Sign, nameof(tolerance));
        if (quantity.Kind == QuantityKind.ToTaste)
        {
            return new DisplayedQuantity(quantity.Kind, null, null);
        }
        if (quantity.Unit is not { Dimension: Dimension.Volume, System: UnitSystem.Us } unit)
        {
            throw new ArgumentException(
                "Only US customary volumes can be displayed here.",
                nameof(quantity)
            );
        }
        var perUnit = unit.ToBase / Unit.Teaspoon.ToBase;
        var low = RoundToDisplayAmount(quantity.Lo * perUnit, tolerance);
        var high = quantity.Hi is { } hi ? RoundToDisplayAmount(hi * perUnit, tolerance) : null;
        return new DisplayedQuantity(quantity.Kind, low, high);
    }

    internal static DisplayAmount RoundTeaspoons(Rational teaspoons, Rational tolerance) =>
        RoundToDisplayAmount(teaspoons, tolerance, teaspoonsOnly: true);

    private static DisplayAmount RoundToDisplayAmount(
        Rational teaspoons,
        Rational tolerance,
        bool teaspoonsOnly = false
    )
    {
        if (teaspoons.Sign == 0)
        {
            return BuildDisplayAmount(
                [new DisplayTerm(Rational.Zero, Unit.Teaspoon)],
                isExact: true
            );
        }
        var singles = ListSingleTerms(teaspoons);
        if (teaspoonsOnly)
        {
            singles.RemoveAll(c => c[0].Unit != Unit.Teaspoon);
        }
        if (FindNearest(singles, teaspoons, tolerance) is { } single)
        {
            return BuildDisplayAmount(single, teaspoons);
        }
        if (teaspoons < Eighth)
        {
            return new DisplayAmount(DisplayForm.Pinch, [], IsExact: false);
        }
        if (
            !teaspoonsOnly
            && FindNearest(ListCompoundTerms(teaspoons), teaspoons, tolerance) is { } compound
        )
        {
            return BuildDisplayAmount(compound, teaspoons);
        }
        if (teaspoons < Tablespoon)
        {
            var eighths = RationalRounding.Floor(teaspoons * 8 + new Rational(1, 2));
            return BuildDisplayAmount(
                [new Candidate(new Rational(eighths, 8), Unit.Teaspoon)],
                teaspoons
            );
        }
        return BuildDisplayAmount(
            FindNearest(
                [.. ListSingleTerms(teaspoons), .. ListCompoundTerms(teaspoons)],
                teaspoons,
                tolerance: null
            )!,
            teaspoons
        );
    }

    private static DisplayAmount BuildDisplayAmount(Candidate[] terms, Rational teaspoons) =>
        BuildDisplayAmount(
            [.. terms.Select(t => new DisplayTerm(t.Amount, t.Unit))],
            SumTeaspoons(terms) == teaspoons
        );

    private static DisplayAmount BuildDisplayAmount(DisplayTerm[] terms, bool isExact) =>
        new(DisplayForm.Measure, terms, isExact);

    private static List<Candidate[]> ListSingleTerms(Rational teaspoons)
    {
        var singles = new List<Candidate[]>();
        singles.AddRange(TeaspoonMeasures.Select(a => new[] { new Candidate(a, Unit.Teaspoon) }));
        singles.AddRange(
            TablespoonMeasures.Select(a => new[] { new Candidate(a, Unit.Tablespoon) })
        );
        singles.AddRange(ListCupsNear(teaspoons).Select(a => new[] { new Candidate(a, Unit.Cup) }));
        return singles;
    }

    private static List<Candidate[]> ListCompoundTerms(Rational teaspoons)
    {
        var compounds = new List<Candidate[]>();
        foreach (var second in CompoundTablespoons)
        {
            foreach (var lead in ListCupsNear(teaspoons - second * Tablespoon))
            {
                compounds.Add([
                    new Candidate(lead, Unit.Cup),
                    new Candidate(second, Unit.Tablespoon),
                ]);
            }
        }
        foreach (var lead in (Rational[])[1, 2, 3])
        {
            foreach (var second in CompoundTeaspoons)
            {
                compounds.Add([
                    new Candidate(lead, Unit.Tablespoon),
                    new Candidate(second, Unit.Teaspoon),
                ]);
            }
        }
        return compounds;
    }

    /// <summary>Lists the quarter and third cups, from a quarter cup up, on either side of the teaspoons.</summary>
    private static IEnumerable<Rational> ListCupsNear(Rational teaspoons)
    {
        var seen = new HashSet<Rational>();
        foreach (var denominator in CupDenominators)
        {
            var steps = teaspoons / Cup * denominator;
            var floor = RationalRounding.Floor(steps);
            foreach (var step in (BigInteger[])[floor, floor + 1])
            {
                var cups = new Rational(step, denominator);
                if (step >= 1 && seen.Add(cups))
                {
                    yield return cups;
                }
            }
        }
    }

    private static Candidate[]? FindNearest(
        List<Candidate[]> candidates,
        Rational teaspoons,
        Rational? tolerance
    ) =>
        candidates
            .Where(c => tolerance is not { } t || MeasureDistance(c, teaspoons) <= t * teaspoons)
            .OrderBy(c => MeasureDistance(c, teaspoons))
            .ThenBy(c => c.Length)
            .ThenBy(CalculateCost)
            .ThenByDescending(c => c[0].Amount * c[0].Unit.ToBase)
            .FirstOrDefault();

    private static Rational MeasureDistance(Candidate[] terms, Rational teaspoons)
    {
        var difference = SumTeaspoons(terms) - teaspoons;
        return difference.Sign < 0 ? Rational.Zero - difference : difference;
    }

    private static int CalculateCost(Candidate[] terms) =>
        terms.Sum(t =>
            t.Amount.Denominator switch
            {
                var d when d.IsOne => 0,
                var d when d == 2 => 1,
                var d when d == 4 => 2,
                var d when d == 3 => 3,
                var d when d == 8 => 4,
                _ => 5,
            }
        );

    private static Rational SumTeaspoons(IEnumerable<Candidate> terms) =>
        terms.Aggregate(Rational.Zero, (total, t) =>
            total + t.Amount * (t.Unit.ToBase / Unit.Teaspoon.ToBase)
        );

    private sealed record Candidate(Rational Amount, Unit Unit);
}
