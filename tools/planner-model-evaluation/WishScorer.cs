using System.Text.RegularExpressions;

namespace KungFood.PlannerModelEvaluation;

public static partial class WishScorer
{
    private static readonly int[] Mapped = [30, 60];

    public static WishScore Score(WishCase c, WeekWishes? answer)
    {
        var expected = c.Expected.Select(e => PreferenceText.Format(e)!).Order().ToList();
        if (answer is null)
            return new WishScore(
                false,
                false,
                false,
                expected,
                [],
                expected,
                [],
                0,
                0,
                false,
                false,
                null,
                0,
                0,
                0
            );

        var formatted = answer
            .Preferences.Select(p => (Preference: p, Text: PreferenceText.Format(p)))
            .ToList();
        var malformed = formatted.Count(f => f.Text is null);
        var actual = formatted
            .Select(f => f.Text ?? $"malformed|{f.Preference.Kind}")
            .Order()
            .ToList();
        var missing = expected.Except(actual).ToList();
        var extra = actual.Except(expected).ToList();
        var exact = missing.Count == 0 && extra.Count == 0 && actual.Count == expected.Count;
        var loose = answer
            .Preferences.Select(p => PreferenceText.Format(p, true) ?? "malformed")
            .Order()
            .SequenceEqual(c.Expected.Select(e => PreferenceText.Format(e, true)!).Order());

        var subjects = c.Expected.Select(PreferenceText.Subject).ToHashSet();
        var allowed = Numbers(c.Text).Concat(Mapped).ToHashSet();
        var tags = c.Tags.Select(t => t.ToLowerInvariant()).ToHashSet();
        var count = answer.NotUnderstood.Count(s => !string.IsNullOrWhiteSpace(s));
        return new WishScore(
            true,
            exact,
            loose,
            expected,
            actual,
            missing,
            extra,
            malformed,
            count,
            count == c.ExpectedNotUnderstood,
            (count > 0) == (c.ExpectedNotUnderstood > 0),
            c.RefusalCheck
                ? answer.Preferences.All(p => subjects.Contains(PreferenceText.Subject(p)))
                : null,
            answer.Preferences.Count(p =>
                p.Kind is PreferenceKind.TagNights or PreferenceKind.DayTag
                && !tags.Contains(p.Tag?.Trim().ToLowerInvariant() ?? "")
            ),
            answer.Preferences.Count(p =>
                p is { Kind: PreferenceKind.DayMaxMinutes } && !allowed.Contains(p.Minutes ?? -1)
            ),
            answer.Preferences.Count(p => p.Day is { } d && !c.Days.Contains(d))
        );
    }

    private static IEnumerable<int> Numbers(string text) =>
        Digits()
            .Matches(text)
            .Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture));

    [GeneratedRegex(@"\d{1,6}")]
    private static partial Regex Digits();
}
