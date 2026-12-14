using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Calendar;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Calendar;

// What the calendar tests do over and over, each through the bus. The clock of the system reads Monday 2026-12-07 09:00 UTC unless a test sets it.
internal static class CalendarScenes
{
    public static readonly DateOnly Week = new(2026, 12, 14);

    // With the clock on 2026-12-07 the window is 2026-11-09 to 2027-03-07.
    public static readonly DateOnly FirstDay = new(2026, 11, 9);
    public static readonly DateOnly LastDay = new(2027, 3, 7);

    public static DateOnly Day(int fromMonday) => Week.AddDays(fromMonday);

    public static async Task<Recipe> MakeRecipe(this UseCaseSystem app, Caller who, string title) =>
        (await app.Send<Result<Recipe>>(new CreateRecipe(who, title, [], []))).Value;

    public static Task<Result<WeekPlanView>> PlanRecipe(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        DateOnly day,
        long? numerator = null,
        long? denominator = null,
        string? note = null
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
                MondayOf(day),
                day,
                PlannedMealKind.Recipe,
                recipe.Id,
                numerator,
                denominator,
                null,
                note
            )
        );

    public static Task<Result<WeekPlanView>> PlanEatingOut(
        this UseCaseSystem app,
        Caller who,
        DateOnly day,
        string? note = null
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
                MondayOf(day),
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
        this UseCaseSystem app,
        Caller who,
        Guid sourceMealId,
        DateOnly day
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
                MondayOf(day),
                day,
                PlannedMealKind.Leftovers,
                null,
                null,
                null,
                null,
                null,
                sourceMealId
            )
        );

    public static PlannedMealView MealOn(WeekPlanView view, DateOnly day, int position) =>
        view.Meals.Single(m => m.Meal.Day == day && m.Meal.Position == position);

    public static async Task<string> TurnOn(this UseCaseSystem app, Caller who) =>
        (await app.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(who))).Value.Secret;

    public static Task<Result<string>> ReadFeed(this UseCaseSystem app, string? secret) =>
        app.Send<Result<string>>(new ReadCalendarFeed(secret));

    public static async Task<string> FeedText(this UseCaseSystem app, string secret) =>
        (await app.ReadFeed(secret)).Value;

    public static string[] Summaries(string text) =>
        [
            .. text.Replace("\r\n ", "")
                .Split("\r\n")
                .Where(l => l.StartsWith("SUMMARY:"))
                .Select(l => l["SUMMARY:".Length..]),
        ];

    private static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
