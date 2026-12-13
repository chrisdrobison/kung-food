using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.CookLog;

// What the cook log tests do over and over, each through the bus. The clock of the system reads 2026-12-07 UTC unless a test sets it.
internal static class CookLogScenes
{
    public static readonly DateOnly Today = new(2026, 12, 7);
    public static readonly DateTimeOffset Noon = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    public static CookLogDraft Draft(
        DateOnly? on = null,
        string? note = null,
        long? numerator = null,
        long? denominator = null,
        params CookLogVerdictDraft[] verdicts
    ) => new(on ?? Today, numerator, denominator, note, verdicts);

    public static CookLogVerdictDraft Says(Guid eater, Verdict verdict, string? note = null) =>
        new(eater, verdict, note);

    public static async Task<Recipe> MakeRecipe(this UseCaseSystem app, Caller who, string title) =>
        (await app.Send<Result<Recipe>>(new CreateRecipe(who, title, [], []))).Value;

    public static async Task<Eater> AddEater(this UseCaseSystem app, Caller who, string name) =>
        (await app.Send<Result<Eater>>(new AddEater(who, name, []))).Value;

    public static Task<Result<CookLogEntry>> Record(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        CookLogDraft draft
    ) => app.Send<Result<CookLogEntry>>(new RecordCookLogEntry(who, recipe.Id, draft));

    public static async Task<CookLogEntry> Recorded(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        CookLogDraft draft
    ) => (await app.Record(who, recipe, draft)).Value;

    public static Task<Result<CookLogEntry>> Change(
        this UseCaseSystem app,
        Caller who,
        CookLogEntry entry,
        CookLogDraft draft
    ) =>
        app.Send<Result<CookLogEntry>>(
            new ChangeCookLogEntry(who, entry.RecipeId, entry.Id, draft)
        );

    public static async Task<IReadOnlyList<CookLogEntry>> Entries(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe
    ) =>
        (
            await app.Send<Result<IReadOnlyList<CookLogEntry>>>(new ListCookLog(who, recipe.Id))
        ).Value;

    public static async Task<CookLogSummary?> SummaryOf(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe
    ) => (await app.Send<Result<Recipe>>(new GetRecipe(who, recipe.Id))).Value.CookLog;
}
