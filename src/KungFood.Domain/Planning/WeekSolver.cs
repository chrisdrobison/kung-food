namespace KungFood.Domain.Planning;

/// <summary>
/// Chooses a recipe for each night as a whole week: a beam search over nights in date order. Each night offers its best
/// <see cref="PerNight"/> candidates by night points; the <see cref="Beam"/> best partial weeks by night points plus week points
/// (<see cref="WeekProposalScoring.ForJoining"/>, meals already planned included) go on; a recipe is used at most once. Equal points
/// break by <see cref="WeekTieBreak"/>, then by id, at every step, so the same facts and week always give the same answer.
/// </summary>
public static class WeekSolver
{
    public const int PerNight = 40;
    public const int Beam = 200;
    public const int Alternates = 2;

    private sealed record Partial(
        int Points,
        IReadOnlyList<PlacedMeal> Placed,
        IReadOnlyList<WeekCandidate?> Picks
    );

    /// <param name="monday">The week's Monday, which seeds the tie-break.</param>
    /// <param name="nights">The nights to fill, in date order.</param>
    /// <param name="planned">The meals the week already holds.</param>
    public static IReadOnlyList<SolvedNight> Solve(
        DateOnly monday,
        IReadOnlyList<SolverNight> nights,
        IReadOnlyList<PlacedMeal> planned
    )
    {
        var keys = nights
            .SelectMany(n => n.Candidates)
            .Select(c => c.Recipe.Id)
            .Distinct()
            .ToDictionary(id => id, id => WeekTieBreak.Key(id, monday));
        int Order(WeekCandidate? a, WeekCandidate? b) =>
            (a, b) switch
            {
                (null, null) => 0,
                (null, _) => -1,
                (_, null) => 1,
                _ => keys[a.Recipe.Id].CompareTo(keys[b.Recipe.Id]) is var k and not 0
                    ? k
                    : a.Recipe.Id.CompareTo(b.Recipe.Id),
            };

        var cut = nights
            .Select(n =>
                n.Candidates.OrderByDescending(c => c.NightPoints)
                    .ThenBy(c => keys[c.Recipe.Id])
                    .ThenBy(c => c.Recipe.Id)
                    .Take(PerNight)
                    .ToList()
            )
            .ToList();

        List<Partial> beam = [new(0, planned, [])];
        for (var i = 0; i < nights.Count; i++)
        {
            var day = nights[i].Day;
            List<Partial> grown = [];
            foreach (var partial in beam)
            {
                var open = cut[i].Where(c => !partial.Picks.Any(p => p?.Recipe.Id == c.Recipe.Id));
                var any = false;
                foreach (var c in open)
                {
                    any = true;
                    grown.Add(
                        new Partial(
                            partial.Points
                                + c.NightPoints
                                + WeekProposalScoring.ForJoining(partial.Placed, day, c.Profile),
                            [.. partial.Placed, new PlacedMeal(day, c.Profile)],
                            [.. partial.Picks, c]
                        )
                    );
                }
                if (!any)
                    grown.Add(partial with { Picks = [.. partial.Picks, null] });
            }
            grown.Sort(
                (a, b) =>
                {
                    if (a.Points != b.Points)
                        return b.Points.CompareTo(a.Points);
                    for (var k = 0; k < a.Picks.Count; k++)
                        if (Order(a.Picks[k], b.Picks[k]) is var o and not 0)
                            return o;
                    return 0;
                }
            );
            beam = grown.Count > Beam ? grown[..Beam] : grown;
        }

        var best = beam[0];
        var chosen = best.Picks.Where(p => p is not null).Select(p => p!.Recipe.Id).ToHashSet();
        List<SolvedNight> solved = [];
        for (var i = 0; i < nights.Count; i++)
        {
            var day = nights[i].Day;
            if (best.Picks[i] is not { } pick)
            {
                solved.Add(new SolvedNight(day, null, []));
                continue;
            }
            var rest = RestOfWeek(best, planned.Count, i);
            var alternates = cut[i]
                .Where(c => !chosen.Contains(c.Recipe.Id))
                .Select(c =>
                    (
                        Candidate: c,
                        Total: c.NightPoints + WeekProposalScoring.ForJoining(rest, day, c.Profile)
                    )
                )
                .OrderByDescending(x => x.Total)
                .ThenBy(x => keys[x.Candidate.Recipe.Id])
                .ThenBy(x => x.Candidate.Recipe.Id)
                .Take(Alternates)
                .Select(x => x.Candidate);
            solved.Add(
                new SolvedNight(
                    day,
                    new SolvedPick(pick, LinksOf(rest, day, pick)),
                    [.. alternates.Select(a => new SolvedPick(a, LinksOf(rest, day, a)))]
                )
            );
        }
        return solved;
    }

    // Every meal of the week but the pick on night `skip`: the planned meals and the other picks.
    private static List<PlacedMeal> RestOfWeek(Partial week, int plannedCount, int skip)
    {
        var rest = week.Placed.ToList();
        rest.RemoveAt(plannedCount + week.Picks.Take(skip).Count(p => p is not null));
        return rest;
    }

    private static WeekLinks LinksOf(
        IReadOnlyList<PlacedMeal> rest,
        DateOnly day,
        WeekCandidate candidate
    )
    {
        var profile = candidate.Profile;
        var best = rest.Select(o =>
                (Meal: o, Shared: profile.Fresh.Keys.Where(o.Profile.Fresh.ContainsKey).ToList())
            )
            .Where(x => x.Shared.Count > 0)
            .OrderByDescending(x => x.Shared.Count)
            .ThenBy(x => x.Meal.Day)
            .FirstOrDefault();
        return new WeekLinks(
            best.Meal is null
                ? []
                :
                [
                    .. best
                        .Shared.Select(id => profile.Fresh[id])
                        .Order(StringComparer.OrdinalIgnoreCase)
                        .Take(WeekProposalScoring.SharedFreshFoodsMaxPerPair),
                ],
            best.Meal?.Day,
            [.. profile.Groups.Where(g => !rest.Any(o => o.Profile.Groups.Contains(g))).Order()]
        );
    }
}
