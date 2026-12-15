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

    public static WeekProposal Propose(WeekProposalFacts facts)
    {
        var verdicts = facts.Verdicts.ToLookup(v => v.RecipeId);
        var plannedIds = facts.PlannedThisWeek.Select(p => p.RecipeId).ToHashSet();
        var open = facts
            .Recipes.Where(r => !plannedIds.Contains(r.Id) && !facts.Without.Contains(r.Id))
            .ToList();
        var nights = facts.Nights.OrderBy(n => n.Day).ToList();
        var profiles = facts.FoodsByRecipe.ToDictionary(f => f.Key, f => MealProfile.Of(f.Value));

        var leftOut = 0;
        var candidates = nights.Select(_ => new List<WeekCandidate>()).ToList();
        foreach (var recipe in open)
        {
            var profile = ProfileOf(recipe.Id);
            var kept = 0;
            for (var i = 0; i < nights.Count; i++)
            {
                var faults = Faults(nights[i], recipe);
                if (faults.Count == 0)
                    candidates[i].Add(new WeekCandidate(recipe, Score(nights[i], recipe), profile));
                if (faults.Any(f => f.Kind is NightFaultKind.Allergy or NightFaultKind.Avoided))
                    kept++;
            }
            if (nights.Count > 0 && kept == nights.Count)
                leftOut++;
        }

        var solved = WeekSolver.Solve(
            facts.Monday,
            [.. nights.Select((n, i) => new SolverNight(n.Day, candidates[i]))],
            [.. facts.PlannedThisWeek.Select(p => new PlacedMeal(p.Day, ProfileOf(p.RecipeId)))]
        );
        var days = nights
            .Select(
                (night, i) =>
                    new ProposedDay(
                        night.Day,
                        solved[i].Pick is { } pick ? Proposed(night, pick) : null,
                        [.. solved[i].Alternates.Select(a => Proposed(night, a))],
                        [.. night.Eaters.Select(e => new ProposedEater(e.Id, e.Name))],
                        night.BudgetMinutes
                    )
            )
            .ToList();
        return new WeekProposal(days, leftOut);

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
            + (facts.PlannedLastWeek.Contains(recipe.Id) ? WeekProposalScoring.PlannedLastWeek : 0)
            + (
                night.BudgetMinutes is not null && recipe.TotalMinutes is null
                    ? WeekProposalScoring.NoTimeOnBudgetedNight
                    : 0
            );

        DateOnly? LastCooked(ProposalRecipe recipe) =>
            facts.LastCooked.TryGetValue(recipe.Id, out var on) ? on : null;

        ProposedRecipe Proposed(ProposalNight night, SolvedPick pick)
        {
            var recipe = pick.Candidate.Recipe;
            return new(
                recipe.Id,
                recipe.Title,
                WeekProposalReasons.For(
                    NightVerdicts(night, recipe),
                    LastCooked(recipe),
                    facts.Today,
                    facts.PlannedLastWeek.Contains(recipe.Id),
                    night.BudgetMinutes is not null ? recipe.TotalMinutes : null,
                    pick.Links
                )
            );
        }
    }
}
