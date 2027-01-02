using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Planning;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

/// <summary>Reads a week and changes one planned meal at a time.</summary>
[WolverineHandler]
public static class WeekPlanHandlers
{
    public static async Task<Result<WeekPlanView>> Handle(
        GetWeekPlan query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var householdId = query.Caller.HouseholdId;
        return Result.Ok(
            await WeekPlanReading.BuildWeekPlanViewAsync(
                await plans.GetAsync(householdId, query.Monday, cancellationToken),
                householdId,
                households,
                eaters,
                recipes,
                photos,
                cookLog,
                foods,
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
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        var sourceScaleGiven =
            command.SourceScaleNumerator is not null || command.SourceScaleDenominator is not null;
        if (!KindFits(command, sourceScaleGiven))
            return Result.Fail<WeekPlanView>(new PlannedMealKindInvalid());
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        Kitchen.Rational? sourceScale = null;
        if (sourceScaleGiven)
        {
            sourceScale = CookLogRules.ParseScale(
                command.SourceScaleNumerator,
                command.SourceScaleDenominator
            );
            if (sourceScale is null)
                return Result.Fail<WeekPlanView>(
                    new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
                );
        }
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var title = WeekPlanRules.CleanCustomTitle(command.Title);
        if (
            command.Kind == PlannedMealKind.Custom
            && title is null or { Length: > WeekPlanRules.CustomTitleMaxLength }
        )
            return Result.Fail<WeekPlanView>(
                new PlannedMealTitleInvalid(WeekPlanRules.CustomTitleMaxLength)
            );

        Domain.Recipes.Recipe? recipe = null;
        if (command.RecipeId is { } recipeId)
        {
            recipe = await recipes.FindAsync(householdId, recipeId, cancellationToken);
            if (recipe is null)
                return Result.Fail<WeekPlanView>(new NoSuchRecipe());
        }

        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var eating = WeekPlanReading.ResolveEaters(command.EaterIds, roster);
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
            note,
            command.LeftoversOf,
            CustomTitle: title
        );
        IError? refusal = null;
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                if (WeekPlanRules.CountMealsOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay)
                {
                    refusal = new PlanDayFull(WeekPlanRules.MaxMealsPerDay);
                    return null;
                }
                var added = WeekPlanRules.Add(plan, meal);
                if (command.Kind != PlannedMealKind.Leftovers)
                    return added;
                if (WeekPlanRules.FindLeftoversProblem(added) is { } problem)
                {
                    refusal = ToLeftoversError(problem, false);
                    return null;
                }
                return sourceScale is { } raised
                    ? WeekPlanRules.SetScale(added, command.LeftoversOf!.Value, raised)
                    : added;
            },
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(refusal!)
            : Result.Ok(
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        UpdatePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var eating = WeekPlanReading.ResolveEaters(command.EaterIds, roster);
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
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        MovePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        if (command.Position < 0)
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(false));

        IError refusal = new NoSuchPlannedMeal();
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                if (WeekPlanRules.Find(plan, command.MealId) is not { } meal)
                    return null;
                if (
                    meal.Day != command.Day
                    && WeekPlanRules.CountMealsOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay
                )
                {
                    refusal = new PlanDayFull(WeekPlanRules.MaxMealsPerDay);
                    return null;
                }
                var placed = WeekPlanRules.Place(
                    plan,
                    command.MealId,
                    command.Day,
                    command.Position
                );
                if (placed is not null && WeekPlanRules.FindLeftoversProblem(placed) is { } problem)
                {
                    refusal = ToLeftoversError(problem, meal.Kind != PlannedMealKind.Leftovers);
                    return null;
                }
                return placed;
            },
            cancellationToken
        );
        if (kept is null)
            return Result.Fail<WeekPlanView>(refusal);
        return Result.Ok(
            await WeekPlanReading.BuildWeekPlanViewAsync(
                kept,
                householdId,
                households,
                eaters,
                recipes,
                photos,
                cookLog,
                foods,
                cancellationToken
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        RemovePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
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
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        SetPlannedMealSkipped command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var current = await plans.GetAsync(householdId, command.Monday, cancellationToken);
        if (WeekPlanRules.Find(current, command.MealId) is not { } meal)
            return Result.Fail<WeekPlanView>(new NoSuchPlannedMeal());
        if (WeekPlanRules.FindSkipProblem(meal, command.Skipped, command.Today) is { } refusal)
            return Result.Fail<WeekPlanView>(
                refusal == SkipProblem.NotRecipeMeal
                    ? new PlannedMealNotRecipeMeal()
                    : new PlannedMealInTheFuture()
            );
        if (
            command.Skipped
            && (
                await cookLog.ListForPlannedMealsAsync(householdId, [meal.Id], cancellationToken)
            ).Count > 0
        )
            return Result.Fail<WeekPlanView>(new PlannedMealAlreadyRecorded());

        var now = clock.GetUtcNow();
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
                command.Skipped
                    ? WeekPlanRules.Skip(plan, command.MealId, now)
                    : WeekPlanRules.Unskip(plan, command.MealId),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<DateOnly?>> Handle(
        GetNextPlannedDay query,
        IWeekPlanRepository plans,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<DateOnly?>(new NoSuchRecipe());

        return Result.Ok(
            await plans.FindNextPlannedDateAsync(
                householdId,
                query.RecipeId,
                query.From,
                cancellationToken
            )
        );
    }

    private static bool KindFits(AddPlannedMeal command, bool sourceScaleGiven) =>
        command.Kind switch
        {
            PlannedMealKind.Recipe => command.RecipeId is not null
                && command.LeftoversOf is null
                && !sourceScaleGiven
                && command.Title is null,
            PlannedMealKind.EatingOut => command.RecipeId is null
                && command.LeftoversOf is null
                && !sourceScaleGiven
                && command.Title is null,
            PlannedMealKind.Leftovers => command.RecipeId is null
                && (command.LeftoversOf is not null || !sourceScaleGiven)
                && command.Title is null,
            PlannedMealKind.Custom => command.RecipeId is null
                && command.LeftoversOf is null
                && !sourceScaleGiven,
            _ => false,
        };

    private static IError ToLeftoversError(LeftoversProblem problem, bool sourceMoved) =>
        problem switch
        {
            LeftoversProblem.SourceMissing => new NoSuchPlannedMeal(),
            LeftoversProblem.SourceNotRecipe => new LeftoversSourceInvalid(),
            _ => new LeftoversBeforeSource(sourceMoved),
        };
}
