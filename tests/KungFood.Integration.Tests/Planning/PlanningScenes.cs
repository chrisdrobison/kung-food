using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Planning;

// What the planning tests do over and over, each through the bus. A household made by UseCaseSystem has its member and one more eater.
internal static class PlanningScenes
{
    public static readonly DateOnly Week = new(2026, 12, 14);
    public static readonly DateOnly NextWeek = new(2026, 12, 21);

    public static DateOnly Day(int fromMonday) => Week.AddDays(fromMonday);

    public static async Task<Recipe> Recipe(
        this UseCaseSystem app,
        Caller who,
        string title,
        params string[] lines
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;

    public static async Task<Recipe> RecipeTaking(
        this UseCaseSystem app,
        Caller who,
        string title,
        int? totalMinutes,
        params string[] lines
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    [],
                    Facts: new RecipeFactsDraft(TotalMinutes: totalMinutes)
                )
            )
        ).Value;

    public static Task<Recipe> MakeRecipeWith(
        this UseCaseSystem app,
        Caller who,
        string title,
        params IngredientLineDraft[] lines
    ) => Shopping.ShoppingScenes.MakeRecipe(app, who, title, lines);

    public static async Task<Eater> Eater(this UseCaseSystem app, Caller who, string name) =>
        (await app.Send<Result<Eater>>(new AddEater(who, name, []))).Value;

    public static Task<Result<WeekPlanView>> Plan(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        DateOnly day,
        long? numerator = null,
        long? denominator = null,
        IReadOnlyList<Guid>? eaters = null,
        string? note = null,
        DateOnly? week = null
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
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
        this UseCaseSystem app,
        Caller who,
        DateOnly day,
        string? note = null
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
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
        this UseCaseSystem app,
        Caller who,
        Guid sourceMealId,
        DateOnly day,
        long? sourceNumerator = null,
        long? sourceDenominator = null,
        DateOnly? week = null
    ) =>
        app.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who,
                week ?? Week,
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
        this UseCaseSystem app,
        Caller who,
        DateOnly? week = null
    ) => (await app.Send<Result<WeekPlanView>>(new GetWeekPlan(who, week ?? Week))).Value;

    public static Task<Result<WeekPlanView>> Place(
        this UseCaseSystem app,
        Caller who,
        Guid mealId,
        DateOnly day,
        int position
    ) => app.Send<Result<WeekPlanView>>(new PlacePlannedMeal(who, Week, mealId, day, position));

    public static Task<Result<WeekPlanView>> Remove(
        this UseCaseSystem app,
        Caller who,
        Guid mealId
    ) => app.Send<Result<WeekPlanView>>(new RemovePlannedMeal(who, Week, mealId));

    public static Task<Result<WeekPlanView>> Change(
        this UseCaseSystem app,
        Caller who,
        Guid mealId,
        long? numerator,
        long? denominator,
        IReadOnlyList<Guid>? eaters,
        string? note
    ) =>
        app.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(who, Week, mealId, numerator, denominator, eaters, note)
        );

    public static PlannedMealView MealOn(this WeekPlanView view, DateOnly day, int position) =>
        view.Meals.Single(m => m.Meal.Day == day && m.Meal.Position == position);

    public static string[] TitlesOn(this WeekPlanView view, DateOnly day) =>
        [
            .. view
                .Meals.Where(m => m.Meal.Day == day)
                .OrderBy(m => m.Meal.Position)
                .Select(m => m.Title ?? "Eating out"),
        ];

    public static int[] PositionsOn(this WeekPlanView view, DateOnly day) =>
        [.. view.Meals.Where(m => m.Meal.Day == day).Select(m => m.Meal.Position).Order()];

    public static async Task<Guid> OnlyMealOn(
        this UseCaseSystem app,
        Caller who,
        DateOnly day,
        int position = 0
    ) => (await app.Read(who)).MealOn(day, position).Meal.Id;
}
