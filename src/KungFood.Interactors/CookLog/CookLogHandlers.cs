using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.CookLog;

[WolverineHandler]
public static class CookLogHandlers
{
    public static async Task<Result<IReadOnlyList<CookLogEntry>>> Handle(
        ListCookLog query,
        ICookLogRepository cookLog,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<IReadOnlyList<CookLogEntry>>(new NoSuchRecipe());

        var entries = await cookLog.ListAsync(householdId, query.RecipeId, cancellationToken);
        return Result.Ok(CookLogRules.SortNewestFirst(entries.Select(SortVerdicts)));
    }

    public static async Task<Result<CookLogEntry>> Handle(
        RecordCookLogEntry command,
        ICookLogRepository cookLog,
        IWeekPlanRepository plans,
        IRecipeRepository recipes,
        IHouseholdRepository households,
        IEaterRepository eaters,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Result.Fail<CookLogEntry>(new NoSuchRecipe());

        var now = clock.GetUtcNow();
        var basis = new CookLogEntry(
            Guid.CreateVersion7(),
            command.RecipeId,
            default,
            Rational.One,
            null,
            command.Caller.AccountId,
            now,
            []
        );
        var built = await BuildAsync(
            basis,
            command.Entry,
            householdId,
            households,
            eaters,
            now,
            cancellationToken
        );
        if (built.IsFailed)
            return built;

        PlannedMeal? answered = null;
        if (command.PlannedMeal is { } reference)
        {
            var checkedMeal = await CheckPlannedMealAsync(
                reference,
                command.RecipeId,
                householdId,
                plans,
                cookLog,
                cancellationToken
            );
            if (checkedMeal.IsFailed)
                return checkedMeal.ToResult<CookLogEntry>();
            answered = checkedMeal.Value;
        }

        var entry = built.Value with { PlannedMealId = answered?.Id };
        await cookLog.AddAsync(householdId, entry, cancellationToken);
        if (answered is { SkippedAt: not null })
            await plans.UpdateAsync(
                householdId,
                command.PlannedMeal!.Week,
                plan => WeekPlanRules.Unskip(plan, answered.Id),
                cancellationToken
            );
        return Result.Ok(entry);
    }

    public static async Task<Result<CookLogEntry>> Handle(
        UpdateCookLogEntry command,
        ICookLogRepository cookLog,
        IRecipeRepository recipes,
        IHouseholdRepository households,
        IEaterRepository eaters,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Result.Fail<CookLogEntry>(new NoSuchRecipe());
        if (
            await cookLog.FindAsync(
                householdId,
                command.RecipeId,
                command.EntryId,
                cancellationToken
            )
            is not { } current
        )
            return Result.Fail<CookLogEntry>(new NoSuchCookLogEntry());

        var built = await BuildAsync(
            current,
            command.Entry,
            householdId,
            households,
            eaters,
            clock.GetUtcNow(),
            cancellationToken
        );
        if (built.IsFailed)
            return built;

        return await cookLog.ReplaceAsync(householdId, built.Value, cancellationToken)
            ? built
            : Result.Fail<CookLogEntry>(new NoSuchCookLogEntry());
    }

    public static async Task<Result> Handle(
        DeleteCookLogEntry command,
        ICookLogRepository cookLog,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Result.Fail(new NoSuchRecipe());

        return await cookLog.RemoveAsync(
            householdId,
            command.RecipeId,
            command.EntryId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookLogEntry());
    }

    /// <summary>Finds the planned recipe meal of this recipe that has no cook log entry yet.</summary>
    private static async Task<Result<PlannedMeal>> CheckPlannedMealAsync(
        PlannedMealReference reference,
        Guid recipeId,
        Guid householdId,
        IWeekPlanRepository plans,
        ICookLogRepository cookLog,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(reference.Week) is { } problem)
            return Result.Fail<PlannedMeal>(new WeekInvalid(problem));

        var plan = await plans.GetAsync(householdId, reference.Week, cancellationToken);
        if (WeekPlanRules.Find(plan, reference.MealId) is not { } meal)
            return Result.Fail<PlannedMeal>(new NoSuchPlannedMeal());
        if (meal.Kind != PlannedMealKind.Recipe)
            return Result.Fail<PlannedMeal>(new PlannedMealNotRecipeMeal());
        if (meal.RecipeId != recipeId)
            return Result.Fail<PlannedMeal>(new PlannedMealRecipeMismatch());
        if (
            (
                await cookLog.ListForPlannedMealsAsync(householdId, [meal.Id], cancellationToken)
            ).Count > 0
        )
            return Result.Fail<PlannedMeal>(new PlannedMealAlreadyRecorded());
        return Result.Ok(meal);
    }

    /// <summary>Builds the entry from the draft, keeping the id, recipe, recorder and time of <paramref name="basis"/>.</summary>
    private static async Task<Result<CookLogEntry>> BuildAsync(
        CookLogEntry basis,
        CookLogEntryInput draft,
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (CookLogRules.FindDateProblem(draft.CookedOn, today) is { } dateProblem)
            return Result.Fail<CookLogEntry>(new CookLogDateInvalid(dateProblem));
        if (CookLogRules.ParseScale(draft.ScaleNumerator, draft.ScaleDenominator) is not { } scale)
            return Result.Fail<CookLogEntry>(new CookLogScaleInvalid(CookLogRules.ScalePartMax));

        var note = CookLogRules.CleanNote(draft.Note);
        if (note is { Length: > CookLogRules.NoteMaxLength })
            return Result.Fail<CookLogEntry>(new CookLogNoteTooLong(CookLogRules.NoteMaxLength));

        var roster = await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.BuildRoster(
                household,
                await eaters.ListAsync(householdId, cancellationToken)
            )
            : [];
        List<EaterVerdict> verdicts = [];
        foreach (var given in draft.Verdicts)
        {
            if (verdicts.Any(v => v.EaterId == given.EaterId))
                return Result.Fail<CookLogEntry>(
                    new CookLogVerdictInvalid(CookLogVerdictProblem.RepeatedEater, given.EaterId)
                );

            var name = roster.FirstOrDefault(e => e.Id == given.EaterId)?.Name
                ?? basis.Verdicts.FirstOrDefault(v => v.EaterId == given.EaterId)?.EaterName;
            if (name is null)
                return Result.Fail<CookLogEntry>(
                    new CookLogVerdictInvalid(CookLogVerdictProblem.UnknownEater, given.EaterId)
                );

            var verdictNote = CookLogRules.CleanNote(given.Note);
            if (verdictNote is { Length: > CookLogRules.VerdictNoteMaxLength })
                return Result.Fail<CookLogEntry>(
                    new CookLogNoteTooLong(CookLogRules.VerdictNoteMaxLength, given.EaterId)
                );

            verdicts.Add(new EaterVerdict(given.EaterId, name, given.Verdict, verdictNote));
        }

        return Result.Ok(
            SortVerdicts(
                basis with
                {
                    CookedOn = draft.CookedOn!.Value,
                    Scale = scale,
                    Note = note,
                    Verdicts = verdicts,
                }
            )
        );
    }

    private static CookLogEntry SortVerdicts(CookLogEntry entry) =>
        entry with
        {
            Verdicts =
            [
                .. entry
                    .Verdicts.OrderBy(v => v.EaterName, StringComparer.InvariantCultureIgnoreCase)
                    .ThenBy(v => v.EaterId),
            ],
        };
}
