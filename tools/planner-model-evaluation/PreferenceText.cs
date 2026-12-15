using System.Globalization;

namespace KungFood.PlannerModelEvaluation;

/// <summary>
/// The compact text of a preference, such as <c>TagNights|soup|1|-</c> (a dash is no upper limit), used for the expected answers
/// and for comparing. Tags and foods are lower case.
/// </summary>
public static class PreferenceText
{
    public static Preference Parse(string text)
    {
        var p = text.Split('|');
        var kind = Enum.Parse<PreferenceKind>(p[0]);
        return kind switch
        {
            PreferenceKind.TagNights => new(
                kind,
                p[1],
                Count(p[2]),
                Count(p[3]),
                null,
                null,
                null,
                null
            ),
            PreferenceKind.ProteinNights => new(
                kind,
                null,
                Count(p[2]),
                Count(p[3]),
                Enum.Parse<WishGroup>(p[1]),
                null,
                null,
                null
            ),
            PreferenceKind.DayProtein => new(
                kind,
                null,
                null,
                null,
                Enum.Parse<WishGroup>(p[2]),
                Enum.Parse<PlanDay>(p[1]),
                null,
                null
            ),
            PreferenceKind.DayTag => new(
                kind,
                p[2],
                null,
                null,
                null,
                Enum.Parse<PlanDay>(p[1]),
                null,
                null
            ),
            PreferenceKind.DayMaxMinutes => new(
                kind,
                null,
                null,
                null,
                null,
                Enum.Parse<PlanDay>(p[1]),
                Count(p[2]),
                null
            ),
            _ => new(kind, null, null, null, null, null, null, p[1]),
        };
    }

    /// <summary>The compact text of a preference, or null when a field its kind needs is missing or out of range.</summary>
    public static string? Format(Preference p, bool foldPlurals = false)
    {
        var tag = p.Tag?.Trim().ToLowerInvariant();
        var food = p.Food?.Trim().ToLowerInvariant();
        if (foldPlurals && food is not null)
            food = Singular(food);
        return p.Kind switch
        {
            PreferenceKind.TagNights when tag is { Length: > 0 } && Range(p) =>
                $"TagNights|{tag}|{Show(p.Min)}|{Show(p.Max)}",
            PreferenceKind.ProteinNights when p.Group is { } g && Range(p) =>
                $"ProteinNights|{g}|{Show(p.Min)}|{Show(p.Max)}",
            PreferenceKind.DayProtein when p is { Day: { } d, Group: { } g } =>
                $"DayProtein|{d}|{g}",
            PreferenceKind.DayTag when p.Day is { } d && tag is { Length: > 0 } =>
                $"DayTag|{d}|{tag}",
            PreferenceKind.DayMaxMinutes when p is { Day: { } d, Minutes: > 0 } =>
                $"DayMaxMinutes|{d}|{p.Minutes}",
            PreferenceKind.UseFood when food is { Length: > 0 } => $"UseFood|{food}",
            PreferenceKind.AvoidFood when food is { Length: > 0 } => $"AvoidFood|{food}",
            _ => null,
        };
    }

    /// <summary>What a preference is about, without its counts or minutes: used to see whether a refused part produced anything.</summary>
    public static string Subject(Preference p) =>
        p.Kind switch
        {
            PreferenceKind.TagNights => $"TagNights|{p.Tag?.Trim().ToLowerInvariant()}",
            PreferenceKind.ProteinNights => $"ProteinNights|{p.Group}",
            PreferenceKind.DayProtein => $"DayProtein|{p.Day}|{p.Group}",
            PreferenceKind.DayTag => $"DayTag|{p.Day}|{p.Tag?.Trim().ToLowerInvariant()}",
            PreferenceKind.DayMaxMinutes => $"DayMaxMinutes|{p.Day}",
            _ => $"{p.Kind}|{Singular(p.Food?.Trim().ToLowerInvariant() ?? "")}",
        };

    public static string Singular(string word) =>
        word.EndsWith("ies", StringComparison.Ordinal) ? word[..^3] + "y"
        : word.EndsWith("oes", StringComparison.Ordinal) ? word[..^2]
        : word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal) ? word[..^1]
        : word;

    private static bool Range(Preference p) => p.Min is >= 0 && (p.Max is null || p.Max >= p.Min);

    private static string Show(int? count) => count?.ToString(CultureInfo.InvariantCulture) ?? "-";

    private static int? Count(string text) =>
        text == "-" ? null : int.Parse(text, CultureInfo.InvariantCulture);
}
