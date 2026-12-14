using KungFood.Domain.CookLog;

namespace KungFood.Domain.Planning;

/// <summary>The words a proposal gives for a pick. They are made from the same facts the points are, and are the only place that wording is written.</summary>
public static class WeekProposalReasons
{
    public const int Max = 3;
    public const int NamesMax = 3;

    private static readonly (Verdict Verdict, string Words)[] Said =
    [
        (Verdict.Loved, "loved it"),
        (Verdict.Liked, "liked it"),
        (Verdict.Refused, "refused it"),
    ];

    public static IReadOnlyList<string> For(
        IReadOnlyList<ProposalVerdict> verdicts,
        DateOnly? lastCooked,
        DateOnly today,
        bool plannedLastWeek,
        int? readyInMinutes = null
    )
    {
        List<string> reasons = [];
        foreach (var (verdict, words) in Said)
        {
            var names = verdicts
                .Where(v => v.Verdict == verdict)
                .Select(v => v.EaterName)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (names.Count > 0)
                reasons.Add($"{Who(names)} {words}");
        }
        if (readyInMinutes is { } minutes)
            reasons.Add(minutes == 1 ? "Ready in 1 minute" : $"Ready in {minutes} minutes");
        if (Recency(lastCooked, today) is { } recency)
            reasons.Add(recency);
        if (plannedLastWeek)
            reasons.Add("Planned last week");
        return [.. reasons.Take(Max)];
    }

    private static string Who(IReadOnlyList<string> names) =>
        names.Count switch
        {
            1 => names[0],
            2 => $"{names[0]} and {names[1]}",
            <= NamesMax => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
            _ => $"{names.Count} people",
        };

    private static string? Recency(DateOnly? lastCooked, DateOnly today)
    {
        if (lastCooked is not { } cooked)
            return "Never cooked";
        var days = today.DayNumber - cooked.DayNumber;
        return days <= 0 ? "Cooked today"
            : days == 1 ? "Cooked yesterday"
            : days <= 14 ? $"Cooked {days} days ago"
            : days >= 29 ? $"Not cooked for {days / 7} weeks"
            : null;
    }
}
