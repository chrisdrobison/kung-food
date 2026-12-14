namespace KungFood.Domain.Planning;

/// <summary>
/// Picks recipes for the empty days of a week by code: leave out what breaks the rules of that night, rank the rest by the points of that night, and give each day,
/// in date order, the best recipe left and the next two as alternates. Ties go by title, ignoring case, then by id. There is no
/// randomness and no clock, so the same facts always give the same answer.
/// </summary>
public static class WeekProposer
{
    public const int Alternates = 2;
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
        var open = facts
            .Recipes.Where(r =>
                !facts.PlannedThisWeek.Contains(r.Id) && !facts.Without.Contains(r.Id)
            )
            .ToList();
        var nights = facts.Nights.OrderBy(n => n.Day).ToList();
        var faults = nights.ToDictionary(
            n => n.Day,
            n => open.ToDictionary(r => r.Id, r => Faults(n, r))
        );
        var leftOut = open.Count(r =>
            nights.Count > 0
            && nights.All(n =>
                faults[n.Day]
                    [r.Id]
                    .Any(f => f.Kind is NightFaultKind.Allergy or NightFaultKind.Avoided)
            )
        );

        var left = open.ToList();
        List<ProposedDay> days = [];
        foreach (var night in nights)
        {
            var ranked = left.Where(r => faults[night.Day][r.Id].Count == 0)
                .OrderByDescending(r => Score(night, r))
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Id)
                .Take(1 + Alternates)
                .ToList();
            left.RemoveAll(ranked.Contains);
            var proposed = ranked.Select(r => Proposed(night, r)).ToList();
            days.Add(
                new ProposedDay(
                    night.Day,
                    proposed.FirstOrDefault(),
                    [.. proposed.Skip(1)],
                    [.. night.Eaters.Select(e => new ProposedEater(e.Id, e.Name))],
                    night.BudgetMinutes
                )
            );
        }
        return new WeekProposal(days, leftOut);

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

        ProposedRecipe Proposed(ProposalNight night, ProposalRecipe recipe) =>
            new(
                recipe.Id,
                recipe.Title,
                WeekProposalReasons.For(
                    NightVerdicts(night, recipe),
                    LastCooked(recipe),
                    facts.Today,
                    facts.PlannedLastWeek.Contains(recipe.Id),
                    night.BudgetMinutes is not null ? recipe.TotalMinutes : null
                )
            );
    }
}
