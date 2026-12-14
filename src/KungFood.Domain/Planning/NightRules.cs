using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// The hard rules for one recipe on one night. The proposer never proposes a recipe with a fault; a check of meals someone else
/// chose reports the same faults. Only the foods the catalogue matched are checked, so no answer promises a meal is safe.
/// </summary>
public static class NightRules
{
    public const int MinBudget = 5;
    public const int MaxBudget = 600;

    public static bool BudgetFits(int minutes) => minutes is >= MinBudget and <= MaxBudget;

    /// <summary>
    /// The faults of a recipe for <paramref name="eaters"/>, the eaters of the night: allergies, then foods avoided (each by food, then
    /// eater), then time, then refusals (by eater). <paramref name="verdicts"/> are the verdicts on this recipe, each with the eater's
    /// latest and the one before. A recipe with no total time passes a budget.
    /// </summary>
    public static IReadOnlyList<NightFault> Faults(
        IReadOnlyList<Eater> eaters,
        int? budgetMinutes,
        IReadOnlyList<LineFood> foods,
        int? totalMinutes,
        IReadOnlyList<ProposalVerdict> verdicts
    )
    {
        List<NightFault> faults = [];
        var conflicts = FoodConflicts.For(foods, eaters);
        faults.AddRange(Foods(conflicts, FoodExclusionKind.Allergy, NightFaultKind.Allergy));
        faults.AddRange(Foods(conflicts, FoodExclusionKind.Avoids, NightFaultKind.Avoided));
        if (budgetMinutes is { } budget && totalMinutes is { } total && total > budget)
            faults.Add(
                new NightFault(NightFaultKind.OverTime, Minutes: total, BudgetMinutes: budget)
            );
        faults.AddRange(
            eaters
                .Where(e =>
                    verdicts.Any(v =>
                        v.EaterId == e.Id
                        && v is { Verdict: Verdict.Refused, Previous: Verdict.Refused }
                    )
                )
                .OrderBy(e => e.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(e => e.Id)
                .Select(e => new NightFault(NightFaultKind.RefusedTwice, e.Id, e.Name))
        );
        return faults;
    }

    private static IEnumerable<NightFault> Foods(
        IReadOnlyList<RecipeFoodConflict> conflicts,
        FoodExclusionKind exclusion,
        NightFaultKind kind
    ) =>
        conflicts
            .Where(c => c.Kind == exclusion)
            .Select(c => new NightFault(kind, c.EaterId, c.EaterName, c.FoodName));
}
