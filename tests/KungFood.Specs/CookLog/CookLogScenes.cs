using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.CookLog;

// What the cook log specs share. The spec clock reads 2026-12-07 UTC.
internal static class CookLogScenes
{
    public static readonly DateOnly Today = new(2026, 12, 7);

    public static CookLogDraft Draft(
        DateOnly? on = null,
        string? note = null,
        long? numerator = null,
        long? denominator = null,
        params CookLogVerdictDraft[] verdicts
    ) => new(on ?? Today, numerator, denominator, note, verdicts);

    public static CookLogVerdictDraft Says(Guid eater, Verdict verdict, string? note = null) =>
        new(eater, verdict, note);

    public static async Task<Recipe> MakeRecipe(
        SpecSystem system,
        SignedUpAccount who,
        string title
    ) => (await system.Send<Result<Recipe>>(new CreateRecipe(who.Caller, title, [], []))).Value;

    public static async Task<Eater> AddEater(SpecSystem system, SignedUpAccount who, string name) =>
        (await system.Send<Result<Eater>>(new AddEater(who.Caller, name, []))).Value;

    public static Task<Result<CookLogEntry>> Record(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        CookLogDraft draft
    ) => system.Send<Result<CookLogEntry>>(new RecordCookLogEntry(who.Caller, recipe.Id, draft));

    public static async Task<CookLogEntry> Recorded(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        CookLogDraft draft
    ) => (await Record(system, who, recipe, draft)).Value;

    public static async Task<IReadOnlyList<CookLogEntry>> Entries(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe
    ) =>
        (
            await system.Send<Result<IReadOnlyList<CookLogEntry>>>(
                new ListCookLog(who.Caller, recipe.Id)
            )
        ).Value;

    public static async Task<CookLogSummary?> SummaryOf(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe
    ) => (await system.Send<Result<Recipe>>(new GetRecipe(who.Caller, recipe.Id))).Value.CookLog;
}
