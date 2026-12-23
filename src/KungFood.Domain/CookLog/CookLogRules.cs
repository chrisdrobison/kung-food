using KungFood.Domain.Eaters;
using KungFood.Kitchen;

namespace KungFood.Domain.CookLog;

/// <summary>What a cook log entry may hold, and what a recipe's entries come to.</summary>
public static class CookLogRules
{
    public const int NoteMaxLength = 1000;
    public const int VerdictNoteMaxLength = 200;
    public const int ScalePartMax = 1_000_000;

    public static readonly DateOnly EarliestDate = new(1900, 1, 1);

    /// <summary>The note trimmed; null when nothing is left.</summary>
    public static string? CleanNote(string? typed) =>
        string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    /// <summary>
    /// The problem with a date cooked, or null. A date a day after <paramref name="todayUtc"/> is allowed so a member
    /// east of the server's time zone can record their own today.
    /// </summary>
    public static CookLogDateProblem? FindDateProblem(DateOnly? cookedOn, DateOnly todayUtc) =>
        cookedOn switch
        {
            null => CookLogDateProblem.Missing,
            { } date when date > todayUtc.AddDays(1) => CookLogDateProblem.Future,
            { } date when date < EarliestDate => CookLogDateProblem.TooOld,
            _ => null,
        };

    /// <summary>The scale as an exact fraction, 1 when neither part is given; null when it is not above 0 or a part is out of range.</summary>
    public static Rational? ParseScale(long? numerator, long? denominator)
    {
        if (numerator is null && denominator is null)
            return Rational.One;
        return numerator is > 0 and <= ScalePartMax && denominator is > 0 and <= ScalePartMax
            ? new Rational(numerator.Value, denominator.Value)
            : null;
    }

    /// <summary>The scale a person typed ("3/2", "0.5") as an exact fraction, 1 when nothing is typed; null when it is not a number above 0 within range.</summary>
    public static Rational? ParseScale(string? typed)
    {
        if (typed is null)
            return Rational.One;
        return
            IngredientLineParser.ParseAmount(typed) is { Sign: > 0 } amount
            && amount.Numerator <= ScalePartMax
            && amount.Denominator <= ScalePartMax
            ? amount
            : null;
    }

    /// <summary>Newest first: by date cooked, then by when it was recorded, then by id.</summary>
    public static IReadOnlyList<CookLogEntry> SortNewestFirst(IEnumerable<CookLogEntry> entries) =>
        [
            .. entries
                .OrderByDescending(e => e.CookedOn)
                .ThenByDescending(e => e.RecordedAt)
                .ThenByDescending(e => e.Id),
        ];

    /// <summary>
    /// The newest verdict of each eater on the roster, by recipe, in the roster's order and under the roster's names.
    /// <paramref name="recent"/> holds each eater's verdicts on a recipe newest first. A recipe with none has no entry.
    /// </summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<ListedVerdict>> ListNewestVerdicts(
        IReadOnlyList<RecipeEaterVerdict> recent,
        IReadOnlyList<Eater> roster
    )
    {
        var places = roster
            .Select((eater, at) => (eater, at))
            .ToDictionary(x => x.eater.Id, x => x);
        return recent
            .Where(v => places.ContainsKey(v.EaterId))
            .GroupBy(v => v.RecipeId)
            .ToDictionary(
                recipe => recipe.Key,
                recipe =>
                    (IReadOnlyList<ListedVerdict>)
                        [
                            .. recipe
                                .DistinctBy(v => v.EaterId)
                                .OrderBy(v => places[v.EaterId].at)
                                .Select(v => new ListedVerdict(
                                    v.EaterId,
                                    places[v.EaterId].eater.Name,
                                    v.Verdict,
                                    v.CookedOn
                                )),
                        ]
            );
    }

    /// <summary>The summary of the entries of one recipe, or null when there are none.</summary>
    public static CookLogSummary? Summarise(IEnumerable<CookLogEntry> entries)
    {
        var newest = SortNewestFirst(entries);
        if (newest.Count == 0)
            return null;

        Dictionary<Guid, LatestVerdict> latest = [];
        foreach (var entry in newest)
        foreach (var verdict in entry.Verdicts)
            latest.TryAdd(
                verdict.EaterId,
                new LatestVerdict(
                    verdict.EaterId,
                    verdict.EaterName,
                    verdict.Verdict,
                    entry.CookedOn,
                    verdict.Note
                )
            );
        return new CookLogSummary(
            newest[0].CookedOn,
            newest.Count,
            [
                .. latest
                    .Values.OrderBy(v => v.EaterName, StringComparer.InvariantCultureIgnoreCase)
                    .ThenBy(v => v.EaterId),
            ],
            newest
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Note))
                .Select(entry => new LastCookNote(entry.Note!, entry.CookedOn))
                .FirstOrDefault()
        );
    }
}
