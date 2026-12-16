using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// Picks recipes for the empty days of a week by code: leave out what breaks the rules of that night, score the rest by the points of
/// that night, and let <see cref="WeekSolver"/> choose the week as a whole. There is no randomness and no clock, so the same facts
/// always give the same answer.
/// </summary>
public static class WeekProposer
{
    public const int Alternates = WeekSolver.Alternates;
    public const int MaxWithout = 100;
    public const int MaxPicks = 100;

    /// <summary>Whether the days are a non-empty list of different days of the week from <paramref name="today"/> on.</summary>
    public static bool DaysFit(DateOnly monday, IReadOnlyList<DateOnly> days, DateOnly today) =>
        days.Count > 0
        && days.Distinct().Count() == days.Count
        && days.All(d => WeekPlanRules.IsInWeek(monday, d) && d >= today);

    /// <summary>The days of the week from <paramref name="today"/> on that hold no meal.</summary>
    public static IReadOnlyList<DateOnly> EmptyDays(WeekPlan plan, DateOnly today) =>
        [
            .. Enumerable
                .Range(0, 7)
                .Select(plan.Monday.AddDays)
                .Where(day => day >= today && WeekPlanRules.CountOn(plan, day) == 0),
        ];

    /// <summary>The first thing wrong with a list of picks to add, or null.</summary>
    public static ProposalPicksProblem? ProblemWithPicks(
        IReadOnlyList<Guid> recipeIds,
        int max = MaxPicks
    ) =>
        recipeIds.Count == 0 ? ProposalPicksProblem.Empty
        : recipeIds.Count > max ? ProposalPicksProblem.TooMany
        : recipeIds.Distinct().Count() != recipeIds.Count ? ProposalPicksProblem.RecipeRepeated
        : null;

    /// <summary>
    /// As <see cref="ProblemWithPicks(IReadOnlyList{Guid}, int)"/> for picks some of which are leftovers of a meal: those name a recipe
    /// already named, so only <paramref name="recipeIds"/> of the other picks must differ, and all picks are counted.
    /// </summary>
    public static ProposalPicksProblem? ProblemWithPicks(
        IReadOnlyList<Guid> recipeIds,
        int leftovers,
        int max = MaxPicks
    ) =>
        recipeIds.Count + leftovers == 0 ? ProposalPicksProblem.Empty
        : recipeIds.Count + leftovers > max ? ProposalPicksProblem.TooMany
        : recipeIds.Distinct().Count() != recipeIds.Count ? ProposalPicksProblem.RecipeRepeated
        : null;

    public static WeekProposal Propose(WeekProposalFacts facts)
    {
        var verdicts = facts.Verdicts.ToLookup(v => v.RecipeId);
        var plannedIds = facts.PlannedThisWeek.Select(p => p.RecipeId).ToHashSet();
        var locked = (facts.Locked ?? []).ToDictionary(l => l.Day, l => l.RecipeId);
        var lockedIds = locked.Values.ToHashSet();
        var open = facts
            .Recipes.Where(r =>
                !plannedIds.Contains(r.Id)
                && !facts.Without.Contains(r.Id)
                && !lockedIds.Contains(r.Id)
            )
            .ToList();
        var nights = facts.Nights.OrderBy(n => n.Day).ToList();
        var preferences = facts.Preferences ?? [];
        var avoided = preferences
            .Where(p => p.Kind == PreferenceKind.AvoidFood)
            .Select(p => p.FoodId!)
            .ToHashSet();
        IReadOnlyList<LineFood> noLines = [];
        var pantryFirst = facts.PantryFirst;
        var onHand = facts.OnHand ?? new HashSet<string>();
        var outOfStock = facts.OutOfStock ?? new HashSet<string>();
        Dictionary<(Guid, DateOnly), PantryFit> fits = [];
        Dictionary<DateOnly, IReadOnlySet<string>> onHandOn = [];
        var useBy = pantryFirst == PantryFirst.Off ? null : facts.UseBy;
        var profiles = facts
            .Recipes.Select(r => r.Id)
            .Concat(facts.FoodsByRecipe.Keys)
            .Distinct()
            .ToDictionary(
                id => id,
                id =>
                    MealProfile.Of(
                        facts.FoodsByRecipe.TryGetValue(id, out var lines) ? lines : noLines,
                        facts.Recipes.FirstOrDefault(r => r.Id == id)?.Tags
                    )
            );

        var lastDayOfWeek = facts.Monday.AddDays(6);
        var useUp = new WeekUseUp(
            [
                .. (useBy ?? new Dictionary<string, FoodUseBy>())
                    .Where(d =>
                        d.Value.Soonest is { } soonest
                        && soonest >= facts.Today
                        && soonest <= lastDayOfWeek
                    )
                    .Select(d => new FoodToUseUp(d.Key, d.Value.Soonest!.Value))
                    .OrderBy(f => f.Date)
                    .ThenBy(f => f.FoodId, StringComparer.Ordinal),
            ],
            WeekProposalScoring.UseUpPoints(pantryFirst)
        );
        var foodNames =
            useUp.Foods.Count == 0
                ? new Dictionary<string, string>()
                : facts
                    .FoodsByRecipe.Values.SelectMany(l => l)
                    .Select(l => l.Food)
                    .DistinctBy(f => f.Id)
                    .ToDictionary(f => f.Id, f => f.Name);

        var leftOut = 0;
        var candidates = nights.Select(_ => new List<WeekCandidate>()).ToList();
        var free = Enumerable
            .Range(0, nights.Count)
            .Where(i => !locked.ContainsKey(nights[i].Day))
            .ToList();
        foreach (
            var i in nights.Index().Where(x => locked.ContainsKey(x.Item.Day)).Select(x => x.Index)
        )
            if (facts.Recipes.FirstOrDefault(r => r.Id == locked[nights[i].Day]) is { } kept)
                candidates[i]
                    .Add(new WeekCandidate(kept, Score(nights[i], kept), ProfileOf(kept.Id)));
        foreach (var recipe in open)
        {
            var profile = ProfileOf(recipe.Id);
            if (avoided.Overlaps(profile.Foods))
                continue;
            var kept = 0;
            foreach (var i in free)
            {
                var faults = Faults(nights[i], recipe);
                if (faults.Count == 0)
                    candidates[i].Add(new WeekCandidate(recipe, Score(nights[i], recipe), profile));
                if (faults.Any(f => f.Kind is NightFaultKind.Allergy or NightFaultKind.Avoided))
                    kept++;
            }
            if (free.Count > 0 && kept == free.Count)
                leftOut++;
        }

        var solved = WeekSolver.Solve(
            facts.Monday,
            [
                .. nights.Select(
                    (n, i) => new SolverNight(n.Day, candidates[i], locked.ContainsKey(n.Day))
                ),
            ],
            [.. facts.PlannedThisWeek.Select(p => new PlacedMeal(p.Day, ProfileOf(p.RecipeId)))],
            facts.LeftoversNights,
            preferences,
            useUp
        );
        var picked = solved
            .Where(n => n.Pick is not null)
            .Select(n => (n.Day, n.Pick!.Candidate.Profile))
            .ToList();
        List<(DateOnly Day, MealProfile Profile)> week =
        [
            .. facts.PlannedThisWeek.Select(p => (p.Day, ProfileOf(p.RecipeId))),
            .. picked,
        ];
        var days = nights
            .Select(
                (night, i) =>
                    new ProposedDay(
                        night.Day,
                        solved[i].Pick is { } pick
                            ? Proposed(night, pick, locked.ContainsKey(night.Day))
                            : null,
                        [.. solved[i].Alternates.Select(a => Proposed(night, a, false, true))],
                        [.. night.Eaters.Select(e => new ProposedEater(e.Id, e.Name))],
                        night.BudgetMinutes,
                        locked.ContainsKey(night.Day),
                        solved[i].CoversLeftovers ? 2 : 1,
                        solved[i].Leftovers is { } of
                            ? new ProposedLeftovers(
                                nights[of.SourceNight].Day,
                                solved[of.SourceNight].Pick!.Candidate.Recipe.Id,
                                solved[of.SourceNight].Pick!.Candidate.Recipe.Title
                            )
                            : null
                    )
            )
            .ToList();
        return new WeekProposal(days, leftOut, [.. preferences.Select(Outcome)]);

        PreferenceOutcome Outcome(WeekPreference p)
        {
            switch (p.Kind)
            {
                case PreferenceKind.Nights:
                    var found = week.Count(m => p.Meal!.Matches(m.Profile));
                    return new(p, found >= p.Min && (p.Max is null || found <= p.Max), found);
                case PreferenceKind.Day:
                    return new(
                        p,
                        solved.Any(n =>
                            n.Day == p.Day
                            && n.Pick is { } pick
                            && p.Meal!.Matches(pick.Candidate.Profile)
                        )
                    );
                case PreferenceKind.UseFood:
                    return new(p, picked.Any(m => m.Profile.Foods.Contains(p.FoodId!)));
                default:
                    return new(p, true);
            }
        }

        List<(DateOnly Day, MealProfile Profile)> MealsBefore(DateOnly day, bool alternate) =>
            alternate
                ? [.. week.Where(m => !(m.Day == day && picked.Contains(m)))]
                : [.. week.Take(facts.PlannedThisWeek.Count + picked.FindIndex(m => m.Day == day))];

        // The foods a meal uses up in time that nothing before it in the week does, as words.
        string? UsesBy(DateOnly day, MealProfile profile, bool alternate) =>
            useUp.Foods.Count == 0
                ? null
                : WeekProposalReasons.UsesBy([
                    .. WeekProposalScoring
                        .UsedUp(
                            [
                                .. MealsBefore(day, alternate)
                                    .Select(m => new PlacedMeal(m.Day, m.Profile)),
                            ],
                            day,
                            profile,
                            useUp.Foods
                        )
                        .Select(f => (foodNames.GetValueOrDefault(f.FoodId, f.FoodId), f.Date)),
                ]);

        // The first preference this meal earned points for: a pick counts when it is within the minimum of the meals before it in
        // the week (the planned ones, then the picks in date order); an alternate when the rest of the week is short of it.
        string? Asked(DateOnly day, MealProfile profile, bool alternate)
        {
            var before = MealsBefore(day, alternate).Select(m => m.Profile).ToList();
            foreach (var p in preferences)
                if (
                    p.Kind switch
                    {
                        PreferenceKind.Day => p.Day == day && p.Meal!.Matches(profile),
                        PreferenceKind.Nights => p.Min > 0
                            && p.Meal!.Matches(profile)
                            && before.Count(b => p.Meal.Matches(b)) < p.Min,
                        PreferenceKind.UseFood => profile.Foods.Contains(p.FoodId!),
                        _ => false,
                    }
                )
                    return WeekProposalReasons.Asked(p);
            return null;
        }

        // A food with a last day is on hand only on nights up to it.
        IReadOnlySet<string> OnHandOn(DateOnly day)
        {
            if (useBy is null)
                return onHand;
            if (!onHandOn.TryGetValue(day, out var set))
                onHandOn[day] = set = onHand
                    .Where(f => useBy.GetValueOrDefault(f)?.LastDay is not { } last || last >= day)
                    .ToHashSet();
            return set;
        }

        PantryFit FitOf(Guid recipeId, DateOnly day)
        {
            if (pantryFirst == PantryFirst.Off)
                return PantryFit.None;
            if (!fits.TryGetValue((recipeId, day), out var fit))
                fits[(recipeId, day)] = fit = PantryFit.Of(
                    facts.FoodsByRecipe.TryGetValue(recipeId, out var lines) ? lines : noLines,
                    facts.UnrecognisedByRecipe?.GetValueOrDefault(recipeId) ?? 0,
                    OnHandOn(day),
                    outOfStock
                );
            return fit;
        }

        MealProfile ProfileOf(Guid recipeId) =>
            profiles.TryGetValue(recipeId, out var profile) ? profile : MealProfile.None;

        IReadOnlyList<NightFault> Faults(ProposalNight night, ProposalRecipe recipe) =>
            NightRules.Faults(
                night.Eaters,
                night.BudgetMinutes,
                facts.FoodsByRecipe.TryGetValue(recipe.Id, out var foods) ? foods : [],
                recipe.TotalMinutes,
                NightVerdicts(night, recipe)
            );

        List<ProposalVerdict> NightVerdicts(ProposalNight night, ProposalRecipe recipe) =>
            [.. verdicts[recipe.Id].Where(v => night.Eaters.Any(e => e.Id == v.EaterId))];

        int Score(ProposalNight night, ProposalRecipe recipe) =>
            NightVerdicts(night, recipe).Sum(v => WeekProposalScoring.ForVerdict(v.Verdict))
            + WeekProposalScoring.ForRecency(LastCooked(recipe), night.Day)
            + WeekProposalScoring.ForUsingFoods(ProfileOf(recipe.Id), preferences)
            + WeekProposalScoring.ForPantry(pantryFirst, FitOf(recipe.Id, night.Day))
            + (facts.PlannedLastWeek.Contains(recipe.Id) ? WeekProposalScoring.PlannedLastWeek : 0)
            + (
                night.BudgetMinutes is not null && recipe.TotalMinutes is null
                    ? WeekProposalScoring.NoTimeOnBudgetedNight
                    : 0
            );

        DateOnly? LastCooked(ProposalRecipe recipe) =>
            facts.LastCooked.TryGetValue(recipe.Id, out var on) ? on : null;

        ProposedRecipe Proposed(
            ProposalNight night,
            SolvedPick pick,
            bool kept,
            bool alternate = false
        )
        {
            var recipe = pick.Candidate.Recipe;
            return new(
                recipe.Id,
                recipe.Title,
                kept
                    ? []
                    : WeekProposalReasons.For(
                        NightVerdicts(night, recipe),
                        LastCooked(recipe),
                        facts.Today,
                        facts.PlannedLastWeek.Contains(recipe.Id),
                        night.BudgetMinutes is not null ? recipe.TotalMinutes : null,
                        pick.Links,
                        Asked(night.Day, pick.Candidate.Profile, alternate),
                        pantryFirst == PantryFirst.Off
                            ? null
                            : WeekProposalReasons.PantryWords(FitOf(recipe.Id, night.Day)),
                        UsesBy(night.Day, pick.Candidate.Profile, alternate)
                    )
            );
        }
    }
}
