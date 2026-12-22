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

/// <summary>Cook log steps the tests share; the clock reads 2026-12-07 UTC unless set.</summary>
internal static class CookLogScenes
{
    public static readonly DateOnly Today = new(2026, 12, 7);
    public static readonly DateTimeOffset Noon = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    public static CookLogEntryInput CreateCookLogDraft(
        DateOnly? on = null,
        string? note = null,
        long? numerator = null,
        long? denominator = null,
        params CookLogVerdictInput[] verdicts
    ) => new(on ?? Today, numerator, denominator, note, verdicts);

    public static CookLogVerdictInput CreateVerdictDraft(
        Guid eater,
        Verdict verdict,
        string? note = null
    ) => new(eater, verdict, note);

    public static async Task<Recipe> MakeRecipe(this UseCaseSystem app, Caller who, string title) =>
        (await app.Send<Result<Recipe>>(new CreateRecipe(who, title, [], []))).Value;

    public static async Task<Eater> AddEater(this UseCaseSystem app, Caller who, string name) =>
        (await app.Send<Result<Eater>>(new AddEater(who, name, []))).Value;

    public static Task<Result<CookLogEntry>> Record(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        CookLogEntryInput draft
    ) => app.Send<Result<CookLogEntry>>(new RecordCookLogEntry(who, recipe.Id, draft));

    public static async Task<CookLogEntry> RecordSuccessfullyAsync(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        CookLogEntryInput draft
    ) => (await app.Record(who, recipe, draft)).Value;

    public static Task<Result<CookLogEntry>> Change(
        this UseCaseSystem app,
        Caller who,
        CookLogEntry entry,
        CookLogEntryInput draft
    ) =>
        app.Send<Result<CookLogEntry>>(
            new UpdateCookLogEntry(who, entry.RecipeId, entry.Id, draft)
        );

    public static async Task<IReadOnlyList<CookLogEntry>> ListCookLogAsync(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe
    ) =>
        (
            await app.Send<Result<IReadOnlyList<CookLogEntry>>>(new ListCookLog(who, recipe.Id))
        ).Value;

    public static async Task<CookLogSummary?> GetCookLogSummaryAsync(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe
    ) => (await app.Send<Result<Recipe>>(new GetRecipe(who, recipe.Id))).Value.CookLog;
}
