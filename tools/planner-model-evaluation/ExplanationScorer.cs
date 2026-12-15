using System.Globalization;
using System.Text.RegularExpressions;

namespace KungFood.PlannerModelEvaluation;

public static partial class ExplanationScorer
{
    public const int MaxLength = 120;

    private static readonly Dictionary<string, int> NumberWords = new()
    {
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["nine"] = 9,
        ["ten"] = 10,
        ["eleven"] = 11,
        ["twelve"] = 12,
        ["fifteen"] = 15,
        ["twenty"] = 20,
        ["thirty"] = 30,
        ["forty"] = 40,
        ["fifty"] = 50,
        ["sixty"] = 60,
        ["ninety"] = 90,
    };

    public static ExplanationScore Score(ExplanationCase c, WeekExplanations? answer)
    {
        var expected = c.Days.Select(d => d.Day).ToList();
        if (answer is null)
            return new ExplanationScore(false, false, expected, [], []);

        var given = answer.Lines.Select(l => l.Day).ToList();
        var missing = expected.Except(given).ToList();
        var extra = given.Except(expected).ToList();
        var daysOk = missing.Count == 0 && extra.Count == 0 && given.Count == expected.Count;
        var lines = answer
            .Lines.Where(l => expected.Contains(l.Day))
            .DistinctBy(l => l.Day)
            .Select(l => ScoreLine(c.Days.First(d => d.Day == l.Day), l.Text))
            .ToList();
        return new ExplanationScore(true, daysOk, missing, extra, lines);
    }

    private static LineScore ScoreLine(DayFacts facts, string text)
    {
        var reasons = string.Join(" ", facts.Reasons);
        var linkText = string.Join(
            " ",
            facts.Links.Select(l => $"{l.Day} {string.Join(" ", l.SharedFreshFoods)}")
        );
        var factText = string.Join(
            " ",
            [
                facts.Title,
                reasons,
                string.Join(" ", facts.ProteinGroups),
                string.Join(" ", facts.FreshFoods),
                linkText,
            ]
        );
        var allowedNumbers = Digits()
            .Matches(factText)
            .Select(m => Value(m.Value))
            .Append(facts.TotalMinutes ?? -1)
            .ToHashSet();
        var numbers = Digits()
            .Matches(text)
            .Select(m => (m.Value, Number: Value(m.Value)))
            .Concat(
                Words()
                    .Matches(text)
                    .Select(m =>
                        (m.Value, Number: (decimal)NumberWords[m.Value.ToLowerInvariant()])
                    )
            );
        var allowedDays = facts.Links.Select(l => l.Day).Append(facts.Day).ToHashSet();
        return new LineScore(
            facts.Day,
            text,
            text.Length,
            text.Length is > 0 and <= MaxLength,
            [.. numbers.Where(n => !allowedNumbers.Contains(n.Number)).Select(n => n.Value)],
            [
                .. InventedLibrary
                    .Foods.Where(f => Mentions(text, f.Name) && !Mentions(factText, f.Name))
                    .Select(f => f.Name),
            ],
            [.. Banned().Matches(text).Select(m => m.Value.ToLowerInvariant()).Distinct()],
            [.. Suggesting().Matches(text).Select(m => m.Value.ToLowerInvariant()).Distinct()],
            [
                .. Enum.GetValues<PlanDay>()
                    .Where(d => !allowedDays.Contains(d) && Mentions(text, d.ToString()))
                    .Select(d => d.ToString()),
            ],
            facts.Reasons.Count > 0 && Plain(text) == Plain(reasons)
        );
    }

    private static bool Mentions(string text, string word) =>
        Regex.IsMatch(
            text,
            $@"\b{Regex.Escape(word)}(?:s|es)?\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

    private static string Plain(string text) => NonLetters().Replace(text.ToLowerInvariant(), "");

    private static decimal Value(string digits) =>
        decimal.Parse(digits.Replace(',', '.'), CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\d+(?:[.,]\d+)?")]
    private static partial Regex Digits();

    [GeneratedRegex(
        @"\b(?:two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty|fifty|sixty|ninety)\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex Words();

    [GeneratedRegex(
        @"\b(?:safe|safely|safety|unsafe|allerg\w*|health\w*|nutri\w*|diet\w*|calorie\w*|gluten|intoleran\w*)\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex Banned();

    [GeneratedRegex(
        @"\b(?:instead|swap|switch|alternatively|rather than|try|consider|substitute|replace|you could|could also|maybe)\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex Suggesting();

    [GeneratedRegex(@"[^\p{L}\p{N}]")]
    private static partial Regex NonLetters();
}
