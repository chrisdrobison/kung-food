using KungFood.Domain.Eaters;

namespace KungFood.Domain.Planning;

/// <summary>
/// Picks recipes for the empty days of a week by code: leave out what must not be proposed, rank the rest by points, and give each day,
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
        var left = open.Where(r => !Excluded(r)).ToList();
        var leftOut = open.Count - left.Count;

        List<ProposedDay> days = [];
        foreach (var day in facts.Days.Order())
        {
            var ranked = left.OrderByDescending(r => Score(r, day))
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Id)
                .Take(1 + Alternates)
                .ToList();
            left.RemoveAll(ranked.Contains);
            var proposed = ranked.Select(Proposed).ToList();
            days.Add(new ProposedDay(day, proposed.FirstOrDefault(), [.. proposed.Skip(1)]));
        }
        return new WeekProposal(days, leftOut);

        bool Excluded(ProposalRecipe recipe) =>
            facts.FoodsByRecipe.TryGetValue(recipe.Id, out var foods)
            && FoodConflicts.Any(foods, facts.Eaters);

        int Score(ProposalRecipe recipe, DateOnly day) =>
            verdicts[recipe.Id].Sum(v => WeekProposalScoring.ForVerdict(v.Verdict))
            + WeekProposalScoring.ForRecency(LastCooked(recipe), day)
            + (facts.PlannedLastWeek.Contains(recipe.Id) ? WeekProposalScoring.PlannedLastWeek : 0);

        DateOnly? LastCooked(ProposalRecipe recipe) =>
            facts.LastCooked.TryGetValue(recipe.Id, out var on) ? on : null;

        ProposedRecipe Proposed(ProposalRecipe recipe) =>
            new(
                recipe.Id,
                recipe.Title,
                WeekProposalReasons.For(
                    [.. verdicts[recipe.Id]],
                    LastCooked(recipe),
                    facts.Today,
                    facts.PlannedLastWeek.Contains(recipe.Id)
                )
            );
    }
}
