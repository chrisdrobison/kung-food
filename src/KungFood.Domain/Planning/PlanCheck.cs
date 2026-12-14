namespace KungFood.Domain.Planning;

/// <summary>
/// <see cref="NightRules"/> applied to meals someone else chose. The faults are the night rules' own; only an allergy blocks. Only the
/// foods the catalogue matched are checked, so a plan with no fault is not promised safe.
/// </summary>
public static class PlanCheck
{
    public static bool Blocks(NightFaultKind kind) => kind == NightFaultKind.Allergy;

    /// <summary>
    /// Each meal, in the order given, with its faults. <paramref name="budgets"/> are the minutes of the days that have a limit. A meal
    /// whose recipe is not among the facts has no fault.
    /// </summary>
    public static IReadOnlyList<CheckedMeal> Check(
        IReadOnlyList<PlanCheckMeal> meals,
        IReadOnlyDictionary<DateOnly, int> budgets,
        PlanCheckFacts facts
    ) =>
        [
            .. meals.Select(
                (meal, index) =>
                {
                    var recipe = facts.Recipes.FirstOrDefault(r => r.Id == meal.RecipeId);
                    if (recipe is null)
                        return new CheckedMeal(index, meal, "", []);
                    var faults = NightRules.Faults(
                        meal.Eaters,
                        budgets.TryGetValue(meal.Day, out var budget) ? budget : null,
                        facts.FoodsByRecipe.TryGetValue(recipe.Id, out var foods) ? foods : [],
                        recipe.TotalMinutes,
                        [
                            .. facts.Verdicts.Where(v =>
                                v.RecipeId == recipe.Id && meal.Eaters.Any(e => e.Id == v.EaterId)
                            ),
                        ]
                    );
                    return new CheckedMeal(
                        index,
                        meal,
                        recipe.Title,
                        [.. faults.Select(f => new PlanFault(f, Blocks(f.Kind)))]
                    );
                }
            ),
        ];
}
