using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>How the meals of a week become recipes on the shopping list.</summary>
public static class WeekShopping
{
    /// <summary>
    /// The scale of each named recipe meal whose recipe is among <paramref name="recipeIds"/>: what goes on the list for it.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Rational> FindMealScales(
        WeekPlan plan,
        IReadOnlyCollection<Guid> mealIds,
        IReadOnlyCollection<Guid> recipeIds
    ) =>
        plan
            .Meals.Where(m =>
                mealIds.Contains(m.Id)
                && m.Kind == PlannedMealKind.Recipe
                && m.RecipeId is { } recipeId
                && recipeIds.Contains(recipeId)
            )
            .ToDictionary(m => m.Id, m => m.Scale);

    /// <summary>
    /// The recipes of the named recipe meals, in the order the plan first has them, each at the exact sum of its meals' scales.
    /// Meals that are not recipe meals are left out; an id the plan does not have is ignored.
    /// </summary>
    public static IReadOnlyList<WeekRecipeScale> SumRecipeScales(
        WeekPlan plan,
        IReadOnlyCollection<Guid> mealIds
    ) =>
        [
            .. plan
                .Meals.Where(m =>
                    mealIds.Contains(m.Id)
                    && m.Kind == PlannedMealKind.Recipe
                    && m.RecipeId is not null
                )
                .GroupBy(m => m.RecipeId!.Value)
                .Select(g => new WeekRecipeScale(
                    g.Key,
                    g.Aggregate(Rational.Zero, (sum, meal) => sum + meal.Scale)
                )),
        ];
}
