namespace KungFood.Domain.Planning;

/// <summary>The rules for the preferences of a request.</summary>
public static class WeekPreferenceRules
{
    public const int Max = 12;
    public const int MaxNights = 7;

    /// <summary>
    /// The first thing wrong with the preferences, or null: more than <see cref="Max"/>, a shape that does not fit its kind, counts
    /// outside 0 to 7 or a maximum under the minimum, a day not being proposed for, or a day with a kept pick.
    /// </summary>
    public static PreferenceProblem? FindProblem(
        IReadOnlyList<WeekPreference> preferences,
        IReadOnlyCollection<DateOnly> days,
        IReadOnlyCollection<DateOnly> keptDays
    )
    {
        if (preferences.Count > Max)
            return PreferenceProblem.TooMany;
        foreach (var p in preferences)
        {
            var fits = p.Kind switch
            {
                PreferenceKind.Nights => p.Meal is { Fits: true }
                    && p.Day is null
                    && p.FoodId is null,
                PreferenceKind.Day => p.Meal is { Fits: true }
                    && p.Day is not null
                    && p.FoodId is null
                    && p.Min == 0
                    && p.Max is null,
                _ => !string.IsNullOrWhiteSpace(p.FoodId)
                    && p.Meal is null
                    && p.Day is null
                    && p.Min == 0
                    && p.Max is null,
            };
            if (!fits)
                return PreferenceProblem.Shape;
            if (
                p.Kind == PreferenceKind.Nights
                && (
                    p.Min is < 0 or > MaxNights
                    || p.Max is { } max && (max < p.Min || max > MaxNights)
                )
            )
                return PreferenceProblem.Counts;
            if (p.Kind == PreferenceKind.Day)
            {
                if (keptDays.Contains(p.Day!.Value))
                    return PreferenceProblem.DayKept;
                if (!days.Contains(p.Day.Value))
                    return PreferenceProblem.DayNotProposed;
            }
        }
        return null;
    }
}
