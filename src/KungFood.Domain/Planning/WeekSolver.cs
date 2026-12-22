namespace KungFood.Domain.Planning;

/// <summary>
/// Chooses a recipe for each night by a beam search over the whole week. The same facts and week always give the same answer (ADR 0076).
/// </summary>
public static class WeekSolver
{
    public const int PerNight = 40;
    public const int Beam = 200;
    public const int Alternates = 2;
    public const int LeftoversReach = 3;
    public const int KindCut = 5;
    public const int UseUpCut = 5;
    public const int UseUpFoodsCut = 8;

    /// <summary>A night's slot: a recipe pick, none, or leftovers of the night at Source.</summary>
    private sealed record Slot(WeekCandidate? Pick, int? Source = null);

    private sealed record Partial(
        int Points,
        IReadOnlyList<PlacedMeal> Placed,
        IReadOnlyList<Slot> Slots,
        int Leftovers
    );

    /// <param name="monday">The week's Monday, which seeds the tie-break.</param>
    /// <param name="nights">The nights to fill, in date order.</param>
    /// <param name="planned">The meals the week already holds.</param>
    /// <param name="leftoversNights">How many nights to give to leftovers; fewer when too few have a pick in reach.</param>
    /// <param name="preferences">The nights and day preferences to score; the others are the caller's to apply.</param>
    /// <param name="useUp">The foods to use up and what the first meal that uses each in time earns.</param>
    public static IReadOnlyList<SolvedNight> Solve(
        DateOnly monday,
        IReadOnlyList<SolverNight> nights,
        IReadOnlyList<PlacedMeal> planned,
        int leftoversNights = 0,
        IReadOnlyList<WeekPreference>? preferences = null,
        WeekUseUp? useUp = null
    )
    {
        useUp ??= WeekUseUp.None;
        preferences =
        [
            .. (preferences ?? []).Where(p =>
                p.Kind is PreferenceKind.Nights or PreferenceKind.Day
            ),
        ];
        var keys = nights
            .SelectMany(n => n.Candidates)
            .Select(c => c.Recipe.Id)
            .Distinct()
            .ToDictionary(id => id, id => WeekTieBreak.ComputeKey(id, monday));
        int CompareCandidates(WeekCandidate? a, WeekCandidate? b) =>
            (a, b) switch
            {
                (null, null) => 0,
                (null, _) => -1,
                (_, null) => 1,
                _ => keys[a.Recipe.Id].CompareTo(keys[b.Recipe.Id]) is var k and not 0
                    ? k
                    : a.Recipe.Id.CompareTo(b.Recipe.Id),
            };
        int CompareSlots(Slot a, Slot b) =>
            CompareCandidates(a.Pick, b.Pick) is var o and not 0
                ? o
                : (a.Source ?? -1).CompareTo(b.Source ?? -1);

        IEnumerable<WeekCandidate> TakeBest(IEnumerable<WeekCandidate> candidates) =>
            candidates
                .OrderByDescending(c => c.NightPoints)
                .ThenBy(c => keys[c.Recipe.Id])
                .ThenBy(c => c.Recipe.Id);

        var cut = nights
            .Select(n =>
            {
                var top = TakeBest(n.Candidates).Take(PerNight).ToList();
                if (n.Locked)
                    return top;
                var extra = preferences
                    .Where(p => p.Kind == PreferenceKind.Nights || p.Day == n.Day)
                    .SelectMany(p =>
                        TakeBest(n.Candidates.Where(c => p.Meal!.Matches(c.Profile))).Take(KindCut)
                    );
                var usingUp = useUp
                    .Foods.OrderBy(f => f.Date)
                    .ThenBy(f => f.FoodId, StringComparer.Ordinal)
                    .Take(UseUpFoodsCut)
                    .Where(f => n.Day <= f.Date)
                    .SelectMany(f =>
                        TakeBest(n.Candidates.Where(c => c.Profile.Foods.Contains(f.FoodId)))
                            .Take(UseUpCut)
                    );
                return top.Concat(extra).Concat(usingUp).DistinctBy(c => c.Recipe.Id).ToList();
            })
            .ToList();

        int Compare(Partial a, Partial b)
        {
            if (a.Points != b.Points)
                return b.Points.CompareTo(a.Points);
            for (var k = 0; k < a.Slots.Count; k++)
                if (CompareSlots(a.Slots[k], b.Slots[k]) is var o and not 0)
                    return o;
            return 0;
        }

        List<Partial> beam = [new(0, planned, [], 0)];
        for (var i = 0; i < nights.Count; i++)
        {
            var day = nights[i].Day;
            List<Partial> grown = [];
            foreach (var partial in beam)
            {
                var open = cut[i]
                    .Where(c => !partial.Slots.Any(p => p.Pick?.Recipe.Id == c.Recipe.Id));
                var any = false;
                foreach (var c in open)
                {
                    any = true;
                    grown.Add(
                        new Partial(
                            partial.Points
                                + c.NightPoints
                                + WeekProposalScoring.ScoreJoining(partial.Placed, day, c.Profile)
                                + WeekProposalScoring.ScorePreferences(
                                    partial.Placed,
                                    day,
                                    c.Profile,
                                    preferences
                                )
                                + WeekProposalScoring.ScoreUsingUp(
                                    partial.Placed,
                                    day,
                                    c.Profile,
                                    useUp
                                ),
                            [.. partial.Placed, new PlacedMeal(day, c.Profile)],
                            [.. partial.Slots, new Slot(c)],
                            partial.Leftovers
                        )
                    );
                }
                if (!any)
                    grown.Add(partial with { Slots = [.. partial.Slots, new Slot(null)] });
                if (
                    !nights[i].Locked
                    && partial.Leftovers < leftoversNights
                    && FindLeftoversSource(partial, nights, i) is { } source
                )
                    grown.Add(
                        partial with
                        {
                            Slots = [.. partial.Slots, new Slot(null, source)],
                            Leftovers = partial.Leftovers + 1,
                        }
                    );
            }
            grown.Sort(Compare);
            // Each count of leftovers nights keeps its own beam, since a leftovers night earns no points and would be cut.
            beam = [.. grown.GroupBy(p => p.Leftovers).SelectMany(g => g.Take(Beam))];
            beam.Sort(Compare);
        }

        var most = beam.Max(p => p.Leftovers);
        var best = beam.First(p => p.Leftovers == most);
        var chosen = best
            .Slots.Where(p => p.Pick is not null)
            .Select(p => p.Pick!.Recipe.Id)
            .ToHashSet();
        List<SolvedNight> solved = [];
        for (var i = 0; i < nights.Count; i++)
        {
            var day = nights[i].Day;
            if (best.Slots[i].Source is { } source)
            {
                solved.Add(new SolvedNight(day, null, [], new SolvedLeftovers(source)));
                continue;
            }
            if (best.Slots[i].Pick is not { } pick)
            {
                solved.Add(new SolvedNight(day, null, []));
                continue;
            }
            if (nights[i].Locked)
            {
                solved.Add(
                    new SolvedNight(
                        day,
                        new SolvedPick(
                            pick,
                            FindLinks(ListOtherMeals(best, planned.Count, i), day, pick)
                        ),
                        [],
                        null,
                        CoversLeftovers(best, i)
                    )
                );
                continue;
            }
            var rest = ListOtherMeals(best, planned.Count, i);
            var alternates = cut[i]
                .Where(c => !chosen.Contains(c.Recipe.Id))
                .Select(c =>
                    (
                        Candidate: c,
                        Total: c.NightPoints
                            + WeekProposalScoring.ScoreJoining(rest, day, c.Profile)
                            + WeekProposalScoring.ScorePreferences(
                                rest,
                                day,
                                c.Profile,
                                preferences
                            )
                            + WeekProposalScoring.ScoreUsingUp(rest, day, c.Profile, useUp)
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
                    new SolvedPick(pick, FindLinks(rest, day, pick)),
                    [.. alternates.Select(a => new SolvedPick(a, FindLinks(rest, day, a)))],
                    null,
                    CoversLeftovers(best, i)
                )
            );
        }
        return solved;
    }

    /// <summary>Lists the planned meals and every pick except the one on night <paramref name="skip"/>.</summary>
    private static List<PlacedMeal> ListOtherMeals(Partial week, int plannedCount, int skip)
    {
        var rest = week.Placed.ToList();
        rest.RemoveAt(plannedCount + week.Slots.Take(skip).Count(p => p.Pick is not null));
        return rest;
    }

    private static bool CoversLeftovers(Partial week, int night) =>
        week.Slots.Any(s => s.Source == night);

    /// <summary>Finds the earliest unused pick one to LeftoversReach days before night <paramref name="i"/>.</summary>
    private static int? FindLeftoversSource(Partial week, IReadOnlyList<SolverNight> nights, int i)
    {
        for (var j = 0; j < i; j++)
        {
            var days = nights[i].Day.DayNumber - nights[j].Day.DayNumber;
            if (
                days is >= 1 and <= LeftoversReach
                && week.Slots[j] is { Pick: not null, Source: null }
                && week.Slots.All(s => s.Source != j)
            )
                return j;
        }
        return null;
    }

    private static WeekLinks FindLinks(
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
