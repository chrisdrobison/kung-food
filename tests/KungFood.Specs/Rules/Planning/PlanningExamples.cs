using KungFood.Domain.Planning;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Planning;

/// <summary>Builds the week of 14 December 2026 and its meals for the planning tests.</summary>
internal static class PlanningExamples
{
    public static readonly DateOnly Week = new(2026, 12, 14);
    public static readonly DateTimeOffset Noon = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    public static DateOnly Day(int fromMonday) => Week.AddDays(fromMonday);

    public static WeekPlan Empty => WeekPlanRules.CreateEmptyPlan(Week);

    public static PlannedMeal RecipeMeal(
        DateOnly day,
        string title,
        Guid? recipe = null,
        Rational? scale = null,
        IReadOnlyList<Guid>? eaters = null,
        string? note = null
    ) =>
        new(
            Guid.NewGuid(),
            day,
            0,
            PlannedMealKind.Recipe,
            recipe ?? Guid.NewGuid(),
            title,
            scale ?? Rational.One,
            eaters ?? [],
            note
        );

    public static PlannedMeal EatingOut(DateOnly day) =>
        new(Guid.NewGuid(), day, 0, PlannedMealKind.EatingOut, null, null, Rational.One, [], null);

    public static PlannedMeal LeftoversOf(PlannedMeal source, DateOnly day) =>
        new(
            Guid.NewGuid(),
            day,
            0,
            PlannedMealKind.Leftovers,
            null,
            null,
            Rational.One,
            [],
            null,
            source.Id
        );

    /// <summary>Builds a plan, adding each meal to the end of its day.</summary>
    public static WeekPlan Planned(params PlannedMeal[] meals) =>
        meals.Aggregate(Empty, WeekPlanRules.Add);

    public static PlannedMeal Meal(WeekPlan plan, DateOnly day, int position) =>
        plan.Meals.Single(m => m.Day == day && m.Position == position);

    public static string[] Titles(WeekPlan plan, DateOnly day) =>
        [
            .. plan
                .Meals.Where(m => m.Day == day)
                .OrderBy(m => m.Position)
                .Select(m => m.RecipeTitle ?? m.Kind.ToString()),
        ];

    public static int[] Positions(WeekPlan plan, DateOnly day) =>
        [.. plan.Meals.Where(m => m.Day == day).Select(m => m.Position).Order()];
}
