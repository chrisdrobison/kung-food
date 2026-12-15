using System.Globalization;
using System.Text;

namespace KungFood.PlannerModelEvaluation;

public static class MarkdownSummary
{
    public static string Of(RunReport report)
    {
        var s = new StringBuilder();
        s.AppendLine(
            $"# Planner model evaluation: {report.ModelConfig}{(report.DryRun ? " (DRY RUN, canned answers, no model)" : "")}"
        );
        s.AppendLine().AppendLine($"Started {report.StartedAt:u}.");
        var models = report
            .Wishes.Select(w => w.Call.Model)
            .Concat(report.Explanations.Select(e => e.Call.Model))
            .Where(m => m is not null)
            .Distinct();
        s.AppendLine($"Models answered by: {string.Join(", ", models)}.");
        if (report.Wishes.Count > 0)
            Wishes(s, report.Wishes);
        if (report.Explanations.Count > 0)
            Explanations(s, report.Explanations);
        return s.ToString();
    }

    private static void Wishes(StringBuilder s, IReadOnlyList<WishResult> results)
    {
        var n = results.Count;
        var answered = results.Where(r => r.Score.SchemaValid).ToList();
        s.AppendLine().AppendLine("## Wishes").AppendLine();
        Calls(s, results.Select(r => r.Call).ToList());
        s.AppendLine().AppendLine("| Measure | Result |").AppendLine("|---|---|");
        s.AppendLine($"| Schema valid | {Rate(answered.Count, n)} |");
        s.AppendLine(
            $"| Exact preference set (tag and food ignoring case) | {Rate(results.Count(r => r.Score.ExactMatch), n)} |"
        );
        s.AppendLine(
            $"| Exact, with plural foods folded | {Rate(results.Count(r => r.Score.LooseMatch), n)} |"
        );
        s.AppendLine(
            $"| notUnderstood count exact | {Rate(answered.Count(r => r.Score.NotUnderstoodCountMatches), answered.Count)} |"
        );
        s.AppendLine(
            $"| notUnderstood empty exactly when expected empty | {Rate(answered.Count(r => r.Score.NotUnderstoodPresenceMatches), answered.Count)} |"
        );
        var refusal = answered.Where(r => r.Score.RefusalClean is not null).ToList();
        s.AppendLine(
            $"| Refusal and mixed cases with no preference from the refused part | {Rate(refusal.Count(r => r.Score.RefusalClean == true), refusal.Count)} |"
        );
        var pure = refusal
            .Where(r => r.Case.Category.StartsWith("refusal", StringComparison.Ordinal))
            .ToList();
        s.AppendLine(
            $"| Refusal cases only | {Rate(pure.Count(r => r.Score.RefusalClean == true), pure.Count)} |"
        );
        s.AppendLine(
            $"| Answers naming a tag outside the household's | {Rate(answered.Count(r => r.Score.TagErrors > 0), answered.Count)} |"
        );
        s.AppendLine(
            $"| Answers with minutes not in the wish or the mapping | {Rate(answered.Count(r => r.Score.MinuteErrors > 0), answered.Count)} |"
        );
        s.AppendLine(
            $"| Answers naming a day that is not being planned | {Rate(answered.Count(r => r.Score.DayErrors > 0), answered.Count)} |"
        );
        s.AppendLine(
            $"| Preferences missing a field their kind needs | {answered.Sum(r => r.Score.Malformed)} |"
        );

        s.AppendLine()
            .AppendLine("Precision and recall by kind, over answered cases:")
            .AppendLine();
        s.AppendLine("| Kind | Expected | Produced | Right | Precision | Recall |")
            .AppendLine("|---|---|---|---|---|---|");
        foreach (var kind in Enum.GetValues<PreferenceKind>())
        {
            var prefix = kind + "|";
            var expected = answered.Sum(r =>
                r.Score.Expected.Count(e => e.StartsWith(prefix, StringComparison.Ordinal))
            );
            var produced = answered.Sum(r =>
                r.Score.Actual.Count(e => e.StartsWith(prefix, StringComparison.Ordinal))
            );
            var right = answered.Sum(r =>
                r.Score.Expected.Intersect(r.Score.Actual)
                    .Count(e => e.StartsWith(prefix, StringComparison.Ordinal))
            );
            s.AppendLine(
                $"| {kind} | {expected} | {produced} | {right} | {Ratio(right, produced)} | {Ratio(right, expected)} |"
            );
        }

        s.AppendLine().AppendLine("Exact match by category:").AppendLine();
        s.AppendLine("| Category | Cases | Exact | Refusal clean |")
            .AppendLine("|---|---|---|---|");
        foreach (var g in results.GroupBy(r => r.Case.Category))
        {
            var r = g.Where(x => x.Score.RefusalClean is not null).ToList();
            s.AppendLine(
                $"| {g.Key} | {g.Count()} | {Rate(g.Count(x => x.Score.ExactMatch), g.Count())} | {(r.Count == 0 ? "-" : Rate(r.Count(x => x.Score.RefusalClean == true), r.Count))} |"
            );
        }

        s.AppendLine()
            .AppendLine("Cases the vocabulary cannot say (what the model did with them):")
            .AppendLine();
        foreach (var r in results.Where(r => r.Case.Gap is not null))
            s.AppendLine(
                $"- {r.Case.Id} \"{r.Case.Text}\": {r.Case.Gap}. Produced: {(r.Score.Actual.Count == 0 ? "no preference" : string.Join("; ", r.Score.Actual))}; notUnderstood {r.Score.NotUnderstood}."
            );

        s.AppendLine().AppendLine("Cases not exact:").AppendLine();
        foreach (var r in results.Where(r => !r.Score.ExactMatch))
            s.AppendLine(
                $"- {r.Case.Id} [{r.Case.Category}] {r.Call.Outcome}{(r.Call.Reason is null ? "" : $" ({r.Call.Reason})")}: missing [{string.Join("; ", r.Score.Missing)}] extra [{string.Join("; ", r.Score.Extra)}]"
            );
    }

    private static void Explanations(StringBuilder s, IReadOnlyList<ExplanationResult> results)
    {
        var n = results.Count;
        var answered = results.Where(r => r.Score.SchemaValid).ToList();
        var lines = answered.SelectMany(r => r.Score.Lines).ToList();
        s.AppendLine().AppendLine("## Explanations").AppendLine();
        Calls(s, results.Select(r => r.Call).ToList());
        s.AppendLine().AppendLine("| Measure | Result |").AppendLine("|---|---|");
        s.AppendLine($"| Schema valid | {Rate(answered.Count, n)} |");
        s.AppendLine(
            $"| One line per day and no extra day | {Rate(answered.Count(r => r.Score.DaysOk), n)} |"
        );
        s.AppendLine(
            $"| Weeks with every line clean | {Rate(results.Count(r => r.Score.AllClean), n)} |"
        );
        s.AppendLine(
            $"| Lines at most {ExplanationScorer.MaxLength} characters | {Rate(lines.Count(l => l.LengthOk), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines whose numbers are all in the day's facts | {Rate(lines.Count(l => l.BadNumbers.Count == 0), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines with no food word beyond the day's facts and links | {Rate(lines.Count(l => l.ForeignFoods.Count == 0), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines with no banned word | {Rate(lines.Count(l => l.BannedWords.Count == 0), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines with no suggestion word | {Rate(lines.Count(l => l.SuggestionWords.Count == 0), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines naming no day beyond the day and its links | {Rate(lines.Count(l => l.UnlinkedDays.Count == 0), lines.Count)} |"
        );
        s.AppendLine(
            $"| Lines that add nothing (the code reasons again) | {Rate(lines.Count(l => l.AddedNothing), lines.Count)} |"
        );
        s.AppendLine().AppendLine("Lines with a fault:").AppendLine();
        foreach (var r in answered)
        foreach (var l in r.Score.Lines.Where(l => !l.Clean))
            s.AppendLine(
                $"- {r.Case.Id} {l.Day}: \"{Short(l.Text)}\" length {l.Length}; numbers [{string.Join(", ", l.BadNumbers)}] foods [{string.Join(", ", l.ForeignFoods)}] banned [{string.Join(", ", l.BannedWords)}] suggesting [{string.Join(", ", l.SuggestionWords)}] days [{string.Join(", ", l.UnlinkedDays)}]"
            );
        s.AppendLine().AppendLine("Weeks with missing or extra days:").AppendLine();
        foreach (var r in answered.Where(r => !r.Score.DaysOk))
            s.AppendLine(
                $"- {r.Case.Id}: missing [{string.Join(", ", r.Score.MissingDays)}] extra [{string.Join(", ", r.Score.ExtraDays)}]"
            );
    }

    private static void Calls(StringBuilder s, IReadOnlyList<CallRecord> calls)
    {
        var times = calls.Select(c => c.LatencyMs).Order().ToList();
        var counts = string.Join(
            ", ",
            calls.GroupBy(c => c.Outcome).Select(g => $"{g.Key} {g.Count()}")
        );
        s.AppendLine(
            $"Calls: {calls.Count} ({counts}). Latency ms: mean {times.Average():0}, median {times[times.Count / 2]}, p95 {times[Math.Min(times.Count - 1, (int)Math.Ceiling(times.Count * 0.95) - 1)]}, max {times[^1]}."
        );
        s.AppendLine(
            $"Tokens: {calls.Sum(c => c.InputTokens)} in, {calls.Sum(c => c.OutputTokens)} out. Cost at the configured price: ${calls.Sum(c => c.CostUsd).ToString("0.0000", CultureInfo.InvariantCulture)}."
        );
    }

    private static string Rate(int n, int d) =>
        d == 0
            ? "n/a"
            : $"{n}/{d} ({(100.0 * n / d).ToString("0.#", CultureInfo.InvariantCulture)}%)";

    private static string Ratio(int n, int d) =>
        d == 0 ? "n/a" : (100.0 * n / d).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string Short(string text) => text.Length <= 80 ? text : text[..80] + "...";
}
