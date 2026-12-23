using KungFood.Application.CookLog;
using KungFood.Contracts;
using KungFood.Domain.CookLog;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class CookLogMapping
{
    public static CookLogSummaryDetail ToDetail(this CookLogSummary summary) =>
        new(
            summary.LastCookedOn,
            summary.TimesCooked,
            [
                .. summary.Verdicts.Select(v => new CookLogLatestVerdictDetail(
                    v.EaterId,
                    v.EaterName,
                    ToKind(v.Verdict),
                    v.CookedOn,
                    v.Note
                )),
            ],
            summary.LastNote is { } note ? new LastCookNoteDetail(note.Text, note.CookedOn) : null
        );

    public static CookLogEntryDetail ToDetail(this CookLogEntry entry) =>
        new(
            entry.Id,
            entry.CookedOn,
            ToFraction(entry.Scale),
            entry.RecordedBy,
            entry.RecordedAt,
            [
                .. entry.Verdicts.Select(v => new CookLogVerdictDetail(
                    v.EaterId,
                    v.EaterName,
                    ToKind(v.Verdict),
                    v.Note
                )),
            ],
            entry.Note
        );

    public static PlannedMealReference? ToReference(this NewCookLogEntry request) =>
        request.PlannedMeal is { } meal ? new PlannedMealReference(meal.Week, meal.MealId) : null;

    public static CookLogVerdictDetail ToDetail(this EaterVerdict v) =>
        new(v.EaterId, v.EaterName, ToKind(v.Verdict), v.Note);

    public static CookLogEntryInput ToDraft(this NewCookLogEntry request) =>
        ToDraft(request.CookedOn, request.Scale, request.Note, request.Verdicts);

    public static CookLogEntryInput ToDraft(this CookLogEntryChanges request) =>
        ToDraft(request.CookedOn, request.Scale, request.Note, request.Verdicts);

    private static CookLogEntryInput ToDraft(
        DateOnly? cookedOn,
        Fraction? scale,
        string? note,
        IReadOnlyList<CookLogVerdictRequest>? verdicts
    ) =>
        new(
            cookedOn,
            scale?.Numerator,
            scale?.Denominator,
            note,
            [
                .. (verdicts ?? []).Select(v => new CookLogVerdictInput(
                    v.EaterId,
                    Enum.Parse<Verdict>(v.Verdict.ToString()),
                    v.Note
                )),
            ]
        );

    private static CookLogVerdictKind ToKind(Verdict verdict) =>
        Enum.Parse<CookLogVerdictKind>(verdict.ToString());

    private static Fraction ToFraction(Rational scale) =>
        new((long)scale.Numerator, (long)scale.Denominator);
}
