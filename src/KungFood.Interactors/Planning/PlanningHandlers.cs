using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

[WolverineHandler]
public static class PlanningHandlers
{
    public static async Task<Result<WeekPlanView>> Handle(
        GetWeekPlan query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.ProblemWithWeek(query.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var householdId = query.Caller.HouseholdId;
        return Result.Ok(
            await ViewAsync(
                await plans.GetAsync(householdId, query.Monday, cancellationToken),
                householdId,
                households,
                eaters,
                recipes,
                cancellationToken
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        AddPlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.ProblemWithWeek(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        if ((command.Kind == PlannedMealKind.Recipe) != (command.RecipeId is not null))
            return Result.Fail<WeekPlanView>(new PlannedMealKindInvalid());
        if (CookLogRules.ScaleOf(command.ScaleNumerator, command.ScaleDenominator) is not { } scale)
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        Domain.Recipes.Recipe? recipe = null;
        if (command.RecipeId is { } recipeId)
        {
            recipe = await recipes.FindAsync(householdId, recipeId, cancellationToken);
            if (recipe is null)
                return Result.Fail<WeekPlanView>(new NoSuchRecipe());
        }

        var roster = await RosterAsync(householdId, households, eaters, cancellationToken);
        var eating = Eating(command.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<WeekPlanView>();

        var meal = new PlannedMeal(
            Guid.CreateVersion7(),
            command.Day,
            0,
            command.Kind,
            recipe?.Id,
            recipe?.Title,
            command.Kind == PlannedMealKind.Recipe ? scale : Kitchen.Rational.One,
            eating.Value,
            note
        );
        var full = false;
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                full = WeekPlanRules.CountOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay;
                return full ? null : WeekPlanRules.Add(plan, meal);
            },
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new PlanDayFull(WeekPlanRules.MaxMealsPerDay))
            : Result.Ok(
                await ViewAsync(kept, householdId, households, eaters, recipes, cancellationToken)
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        ChangePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.ProblemWithWeek(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (CookLogRules.ScaleOf(command.ScaleNumerator, command.ScaleDenominator) is not { } scale)
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var roster = await RosterAsync(householdId, households, eaters, cancellationToken);
        var eating = Eating(command.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<WeekPlanView>();

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan => WeekPlanRules.Change(plan, command.MealId, scale, eating.Value, note),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await ViewAsync(kept, householdId, households, eaters, recipes, cancellationToken)
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        PlacePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.ProblemWithWeek(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        if (command.Position < 0)
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(false));

        var full = false;
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                full =
                    WeekPlanRules.Find(plan, command.MealId) is { } meal
                    && meal.Day != command.Day
                    && WeekPlanRules.CountOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay;
                return full
                    ? null
                    : WeekPlanRules.Place(plan, command.MealId, command.Day, command.Position);
            },
            cancellationToken
        );
        if (kept is null)
            return Result.Fail<WeekPlanView>(
                full ? new PlanDayFull(WeekPlanRules.MaxMealsPerDay) : new NoSuchPlannedMeal()
            );
        return Result.Ok(
            await ViewAsync(kept, householdId, households, eaters, recipes, cancellationToken)
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        RemovePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.ProblemWithWeek(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan => WeekPlanRules.Remove(plan, command.MealId),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await ViewAsync(kept, householdId, households, eaters, recipes, cancellationToken)
            );
    }

    public static async Task<Result<DateOnly?>> Handle(
        GetNextPlanned query,
        IWeekPlanRepository plans,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<DateOnly?>(new NoSuchRecipe());

        return Result.Ok(
            await plans.NextPlannedAsync(householdId, query.RecipeId, query.From, cancellationToken)
        );
    }

    private static async Task<IReadOnlyList<Eater>> RosterAsync(
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.Roster(household, await eaters.ListAsync(householdId, cancellationToken))
            : [];

    // No ids means everyone in the household.
    private static Result<IReadOnlyList<Guid>> Eating(
        IReadOnlyList<Guid>? given,
        IReadOnlyList<Eater> roster
    )
    {
        if (given is null)
            return Result.Ok<IReadOnlyList<Guid>>([.. roster.Select(e => e.Id)]);
        if (given.Count == 0)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Empty)
            );
        if (given.Distinct().Count() != given.Count)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Repeated)
            );
        if (given.Any(id => roster.All(e => e.Id != id)))
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Unknown)
            );
        return Result.Ok<IReadOnlyList<Guid>>([
            .. roster.Where(e => given.Contains(e.Id)).Select(e => e.Id),
        ]);
    }

    private static async Task<WeekPlanView> ViewAsync(
        WeekPlan plan,
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var titles = plan.Meals.Any(m => m.RecipeId is not null)
            ? (await recipes.ListAsync(householdId, null, cancellationToken)).ToDictionary(
                r => r.Id,
                r => r.Title
            )
            : [];
        return WeekPlanRules.View(
            plan,
            await RosterAsync(householdId, households, eaters, cancellationToken),
            titles
        );
    }
}
