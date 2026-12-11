using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Planning;

// What the week plan specs share.
internal static class PlanningScenes
{
    public static readonly DateOnly Week = new(2026, 12, 14);
    public static readonly DateOnly NextWeek = new(2026, 12, 21);

    public static DateOnly Day(int fromMonday) => Week.AddDays(fromMonday);

    public static async Task<Recipe> MakeRecipe(
        SpecSystem system,
        SignedUpAccount who,
        string title
    ) => (await system.Send<Result<Recipe>>(new CreateRecipe(who.Caller, title, [], []))).Value;

    public static Task<Result<WeekPlanView>> PlanRecipe(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        DateOnly day,
        long? numerator = null,
        long? denominator = null,
        IReadOnlyList<Guid>? eaters = null,
        string? note = null,
        DateOnly? week = null
    ) =>
        system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who.Caller,
                week ?? Week,
                day,
                PlannedMealKind.Recipe,
                recipe.Id,
                numerator,
                denominator,
                eaters,
                note
            )
        );

    public static Task<Result<WeekPlanView>> PlanEatingOut(
        SpecSystem system,
        SignedUpAccount who,
        DateOnly day,
        string? note = null
    ) =>
        system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who.Caller,
                Week,
                day,
                PlannedMealKind.EatingOut,
                null,
                null,
                null,
                null,
                note
            )
        );

    public static Task<Result<WeekPlanView>> PlanLeftovers(
        SpecSystem system,
        SignedUpAccount who,
        Guid sourceMealId,
        DateOnly day,
        long? sourceNumerator = null,
        long? sourceDenominator = null
    ) =>
        system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who.Caller,
                Week,
                day,
                PlannedMealKind.Leftovers,
                null,
                null,
                null,
                null,
                null,
                sourceMealId,
                sourceNumerator,
                sourceDenominator
            )
        );

    public static async Task<WeekPlanView> Read(
        SpecSystem system,
        SignedUpAccount who,
        DateOnly? week = null
    ) => (await system.Send<Result<WeekPlanView>>(new GetWeekPlan(who.Caller, week ?? Week))).Value;

    public static Task<Result<WeekPlanView>> Place(
        SpecSystem system,
        SignedUpAccount who,
        Guid mealId,
        DateOnly day,
        int position
    ) =>
        system.Send<Result<WeekPlanView>>(
            new PlacePlannedMeal(who.Caller, Week, mealId, day, position)
        );

    public static PlannedMealView MealOn(WeekPlanView view, DateOnly day, int position) =>
        view.Meals.Single(m => m.Meal.Day == day && m.Meal.Position == position);

    public static string[] TitlesOn(WeekPlanView view, DateOnly day) =>
        [
            .. view
                .Meals.Where(m => m.Meal.Day == day)
                .OrderBy(m => m.Meal.Position)
                .Select(m => m.Title ?? "Eating out"),
        ];

    public static int[] PositionsOn(WeekPlanView view, DateOnly day) =>
        [.. view.Meals.Where(m => m.Meal.Day == day).Select(m => m.Meal.Position).Order()];
}
