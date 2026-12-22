using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// The guards on what a model read from a member's wishes. Pure: an item the rules refuse is left out and its words given back, and the
/// answer is never trusted past the household's own tags, days and catalogue. The model names no food id and does no arithmetic.
/// </summary>
public static class WeekWishReading
{
    public const int MaxTextLength = 500;
    private const int MaxItems = 40;

    public static bool TextFits(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= MaxTextLength;

    public static WeekWishes Read(
        string text,
        WeekWishesAnswer answer,
        IReadOnlyList<string> tags,
        IReadOnlyCollection<DateOnly> days,
        FoodCatalogue catalogue
    )
    {
        var kept = new List<WeekPreference>();
        var limits = new List<WishNightLimit>();
        var left = new List<string>(answer.NotUnderstood);

        foreach (var item in answer.Items.Take(MaxItems))
        {
            if (ReadPreference(item, tags, days, catalogue) is { } preference)
            {
                if (kept.Contains(preference))
                    continue;
                if (kept.Count < WeekPreferenceRules.Max)
                    kept.Add(preference);
                else
                    left.Add(item.Source);
            }
            else if (ReadNightLimit(item, days) is { } night)
            {
                if (limits.All(l => l.Day != night.Day))
                    limits.Add(night);
                else if (!limits.Contains(night))
                    left.Add(item.Source);
            }
            else
                left.Add(item.Source);
        }
        foreach (var item in answer.Items.Skip(MaxItems))
            left.Add(item.Source);

        return new WeekWishes(kept, limits, KeepQuoted(text, left), FindContradictions(kept));
    }

    private static WeekPreference? ReadPreference(
        WishItem item,
        IReadOnlyList<string> tags,
        IReadOnlyCollection<DateOnly> days,
        FoodCatalogue catalogue
    )
    {
        WeekPreference? made = null;
        switch (item.Kind)
        {
            case "nights":
                if (
                    ReadMealKind(item, tags) is { } nights
                    && (item.Min > 0 || item.Max is not null)
                )
                    made = new WeekPreference(
                        PreferenceKind.Nights,
                        nights,
                        item.Min ?? 0,
                        item.Max
                    );
                break;
            case "day":
                if (ReadMealKind(item, tags) is { } meal && ReadDay(item.Day, days) is { } day)
                    made = new WeekPreference(PreferenceKind.Day, meal, Day: day);
                break;
            case "use-food" or "avoid-food":
                if (catalogue.Match(item.Food) is { } food)
                    made = new WeekPreference(
                        item.Kind == "use-food" ? PreferenceKind.UseFood : PreferenceKind.AvoidFood,
                        FoodId: food.Id,
                        FoodName: food.Name
                    );
                break;
        }
        return made is not null && WeekPreferenceRules.FindProblem([made], days, []) is null
            ? made
            : null;
    }

    private static WishNightLimit? ReadNightLimit(
        WishItem item,
        IReadOnlyCollection<DateOnly> days
    ) =>
        item.Kind == "night-minutes"
        && ReadDay(item.Day, days) is { } day
        && item.Minutes is { } minutes
        && NightRules.BudgetFits(minutes)
            ? new WishNightLimit(day, minutes)
            : null;

    private static MealKind? ReadMealKind(WishItem item, IReadOnlyList<string> tags)
    {
        var named =
            (item.Tag is not null ? 1 : 0)
            + (item.Group is not null ? 1 : 0)
            + (item.Meatless == true ? 1 : 0);
        if (named != 1)
            return null;
        if (item.Meatless == true)
            return MealKind.Meatless;
        if (item.Group is { } group)
            return
                Enum.TryParse<FoodCategory>(group.Trim().TrimEnd('s', 'S'), true, out var category)
                && MealKind.FromGroup(category) is { Fits: true } kind
                ? kind
                : null;

        var key = TagKey.BuildTagKey(item.Tag!);
        return tags.FirstOrDefault(t => TagKey.BuildTagKey(t) == key) is { } label
            ? MealKind.FromTag(label)
            : null;
    }

    private static DateOnly? ReadDay(string? named, IReadOnlyCollection<DateOnly> days)
    {
        if (string.IsNullOrWhiteSpace(named))
            return null;
        var text = named.Trim();
        foreach (var day in days)
            if (
                string.Equals(day.DayOfWeek.ToString(), text, StringComparison.OrdinalIgnoreCase)
                || string.Equals(day.ToString("yyyy-MM-dd"), text, StringComparison.Ordinal)
            )
                return day;
        return null;
    }

    /// <summary>Keeps only the parts that quote the member's own words.</summary>
    private static IReadOnlyList<string> KeepQuoted(string text, IEnumerable<string> parts)
    {
        var whole = CollapseWhitespace(text);
        List<string> quoted = [];
        foreach (var part in parts)
        {
            var squeezed = CollapseWhitespace(part);
            if (
                squeezed.Length > 0
                && whole.Contains(squeezed, StringComparison.OrdinalIgnoreCase)
                && !quoted.Contains(part.Trim(), StringComparer.OrdinalIgnoreCase)
            )
                quoted.Add(part.Trim());
        }
        return quoted;
    }

    private static string CollapseWhitespace(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IReadOnlyList<WishContradiction> FindContradictions(
        IReadOnlyList<WeekPreference> all
    )
    {
        List<WishContradiction> found = [];
        for (var i = 0; i < all.Count; i++)
        for (var j = i + 1; j < all.Count; j++)
        {
            var (a, b) = (all[i], all[j]);
            if (
                a.Kind == PreferenceKind.Day
                && b.Kind == PreferenceKind.Day
                && a.Day == b.Day
                && a.Meal != b.Meal
            )
                found.Add(new WishContradiction(WishContradictionKind.SameDay, [i, j]));
            else if (a.Kind != b.Kind && a.FoodId is not null && a.FoodId == b.FoodId)
                found.Add(new WishContradiction(WishContradictionKind.FoodBoth, [i, j]));
            else if (
                a.Kind == PreferenceKind.Nights
                && b.Kind == PreferenceKind.Nights
                && a.Meal == b.Meal
                && (a.Min > b.Max || b.Min > a.Max)
            )
                found.Add(new WishContradiction(WishContradictionKind.MinAboveMax, [i, j]));
        }

        var counted = all.Select((p, at) => (p, at))
            .Where(x => x.p.Kind == PreferenceKind.Nights && x.p.Min > 0)
            .ToList();
        if (counted.Sum(x => x.p.Min) > WeekPreferenceRules.MaxNights)
            found.Add(
                new WishContradiction(
                    WishContradictionKind.TooManyNights,
                    [.. counted.Select(x => x.at)]
                )
            );
        return found;
    }
}
