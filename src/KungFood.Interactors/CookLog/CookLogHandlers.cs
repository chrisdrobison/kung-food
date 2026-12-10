using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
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
        return Result.Ok(CookLogRules.NewestFirst(entries.Select(Tidy)));
    }

    public static async Task<Result<CookLogEntry>> Handle(
        RecordCookLogEntry command,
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

        await cookLog.AddAsync(householdId, built.Value, cancellationToken);
        return built;
    }

    public static async Task<Result<CookLogEntry>> Handle(
        ChangeCookLogEntry command,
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

    // The entry as the draft makes it, keeping what is already on `basis` (id, recipe, who recorded it and when).
    private static async Task<Result<CookLogEntry>> BuildAsync(
        CookLogEntry basis,
        CookLogDraft draft,
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (CookLogRules.DateProblem(draft.CookedOn, today) is { } dateProblem)
            return Result.Fail<CookLogEntry>(new CookLogDateInvalid(dateProblem));
        if (CookLogRules.ScaleOf(draft.ScaleNumerator, draft.ScaleDenominator) is not { } scale)
            return Result.Fail<CookLogEntry>(new CookLogScaleInvalid(CookLogRules.ScalePartMax));

        var note = CookLogRules.CleanNote(draft.Note);
        if (note is { Length: > CookLogRules.NoteMaxLength })
            return Result.Fail<CookLogEntry>(new CookLogNoteTooLong(CookLogRules.NoteMaxLength));

        var roster = await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.Roster(household, await eaters.ListAsync(householdId, cancellationToken))
            : [];
        List<EaterVerdict> verdicts = [];
        foreach (var given in draft.Verdicts)
        {
            if (verdicts.Any(v => v.EaterId == given.EaterId))
                return Result.Fail<CookLogEntry>(
                    new CookLogVerdictInvalid(CookLogVerdictProblem.RepeatedEater)
                );

            var name = roster.FirstOrDefault(e => e.Id == given.EaterId)?.Name
                ?? basis.Verdicts.FirstOrDefault(v => v.EaterId == given.EaterId)?.EaterName;
            if (name is null)
                return Result.Fail<CookLogEntry>(
                    new CookLogVerdictInvalid(CookLogVerdictProblem.UnknownEater)
                );

            var verdictNote = CookLogRules.CleanNote(given.Note);
            if (verdictNote is { Length: > CookLogRules.VerdictNoteMaxLength })
                return Result.Fail<CookLogEntry>(
                    new CookLogNoteTooLong(CookLogRules.VerdictNoteMaxLength)
                );

            verdicts.Add(new EaterVerdict(given.EaterId, name, given.Verdict, verdictNote));
        }

        return Result.Ok(
            Tidy(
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

    private static CookLogEntry Tidy(CookLogEntry entry) =>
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
