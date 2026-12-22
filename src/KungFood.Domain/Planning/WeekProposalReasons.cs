using KungFood.Domain.CookLog;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

namespace KungFood.Domain.Planning;

/// <summary>Words the reasons for a proposed pick.</summary>
public static class WeekProposalReasons
{
    public const int Max = 3;
    public const int NamesMax = 3;
    public const int PantryNamesMax = 2;
    public const int UsesByNamesMax = 2;

    private static readonly (Verdict Verdict, string Words)[] Said =
    [
        (Verdict.Loved, "loved it"),
        (Verdict.Liked, "liked it"),
        (Verdict.Refused, "refused it"),
    ];

    public static IReadOnlyList<string> BuildReasons(
        IReadOnlyList<ProposalVerdict> verdicts,
        DateOnly? lastCooked,
        DateOnly today,
        bool plannedLastWeek,
        int? readyInMinutes = null,
        WeekLinks? links = null,
        string? asked = null,
        string? pantry = null,
        string? usesBy = null
    )
    {
        List<string> reasons = [];
        if (asked is not null)
            reasons.Add(asked);
        if (usesBy is not null)
            reasons.Add(usesBy);
        if (pantry is not null)
            reasons.Add(pantry);
        foreach (var (verdict, words) in Said)
        {
            var names = verdicts
                .Where(v => v.Verdict == verdict)
                .Select(v => v.EaterName)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (names.Count > 0)
                reasons.Add($"{JoinEaterNames(names)} {words}");
        }
        if (readyInMinutes is { } minutes)
            reasons.Add(minutes == 1 ? "Ready in 1 minute" : $"Ready in {minutes} minutes");
        if (links is { SharedFoods.Count: > 0, SharedWith: { } other })
            reasons.Add($"Shares {JoinFoodNames(links.SharedFoods)} with {other.DayOfWeek}");
        if (links is { NewGroups.Count: > 0 })
            reasons.Add($"No {NameProteinGroup(links.NewGroups[0])} yet this week");
        if (DescribeRecency(lastCooked, today) is { } recency)
            reasons.Add(recency);
        if (plannedLastWeek)
            reasons.Add("Planned last week");
        return [.. reasons.Take(Max)];
    }

    /// <summary>The phrase for a pick that earned the points of a preference.</summary>
    public static string DescribePreference(WeekPreference preference) =>
        preference.Kind == PreferenceKind.UseFood
            ? $"Uses the {preference.FoodName?.ToLowerInvariant()} you asked for"
            : preference.Meal!.Type switch
            {
                MealKindType.Tag => $"You asked for {preference.Meal.Tag!.ToLowerInvariant()}",
                MealKindType.Meatless => "You asked for a meatless meal",
                _ => $"You asked for {NameProteinGroup(preference.Meal.Group!.Value)}",
            };

    /// <summary>The words for a pick that uses up food in time: the soonest two, or null when it uses none.</summary>
    public static string? DescribeFoodsUsedUp(IReadOnlyList<(string Name, DateOnly Date)> foods) =>
        foods.Count == 0
            ? null
            : "Uses "
                + string.Join(
                    " and ",
                    foods
                        .OrderBy(f => f.Date)
                        .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                        .Take(UsesByNamesMax)
                        .Select(f => $"the {f.Name.ToLowerInvariant()} by {f.Date.DayOfWeek}")
                );

    /// <summary>The words for the pick, or null when they would not be true or helpful.</summary>
    public static string? DescribePantryFit(PantryFit fit)
    {
        if (fit.Unrecognised > 0 || fit.Counted == 0 || fit.ToBuy.Count > PantryNamesMax)
            return null;
        if (fit.ToBuy.Count == 0)
            return "Pantry has the main foods";
        return fit.Counted > fit.ToBuy.Count
            ? $"Pantry has all but {JoinFoodNames(fit.ToBuy)}"
            : null;
    }

    internal static string JoinFoodNames(IReadOnlyList<string> foods)
    {
        var names = foods.Select(f => f.ToLowerInvariant()).ToList();
        return names.Count == 1
            ? names[0]
            : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
    }

    private static string NameProteinGroup(FoodCategory group) =>
        group switch
        {
            FoodCategory.Meat => "meat",
            FoodCategory.Poultry => "poultry",
            FoodCategory.Seafood => "seafood",
            FoodCategory.Legume => "legumes",
            _ => "eggs",
        };

    private static string JoinEaterNames(IReadOnlyList<string> names) =>
        names.Count switch
        {
            1 => names[0],
            2 => $"{names[0]} and {names[1]}",
            <= NamesMax => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
            _ => $"{names.Count} people",
        };

    private static string? DescribeRecency(DateOnly? lastCooked, DateOnly today)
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
