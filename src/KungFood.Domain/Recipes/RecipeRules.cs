using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

public static class RecipeRules
{
    public const int TitleMaxLength = 200;
    public const int GroupNameMaxLength = 100;
    public const int LineTextMaxLength = 1000;
    public const int FoodMaxLength = 200;
    public const int NoteMaxLength = 500;
    public const int StepTextMaxLength = 5000;
    public const int LineRefMaxLength = 100;
    public const int YieldUnitMaxLength = 60;
    public const int MinutesMax = 10_080;
    public const int NotesMax = 20;
    public const int NoteTextMaxLength = 2000;
    public const int SearchMaxLength = 200;
    public const int SearchResultLimit = 200;

    public static readonly Rational YieldAmountMax = 100_000;

    public static string CleanTitle(string? title) => (title ?? "").Trim();

    /// <summary>
    /// Whole minutes for a time given in seconds, rounded up. Null when there is no time, or when it is more than a week and so cannot be kept.
    /// </summary>
    public static int? MinutesFromSeconds(long? seconds)
    {
        if (seconds is not > 0)
            return null;
        var minutes = (seconds.Value + 59) / 60;
        return minutes > MinutesMax ? null : (int)minutes;
    }

    /// <summary>The notes with their edges trimmed and the empty ones dropped.</summary>
    public static IReadOnlyList<string> CleanNotes(IEnumerable<string?>? notes) =>
        [.. (notes ?? []).Select(CleanOptional).OfType<string>()];

    /// <summary>A name, food or note with its edges trimmed; null when nothing is left.</summary>
    public static string? CleanOptional(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// The first problem with the links of one step, or null: each names a line in <paramref name="knownLines"/>, has a
    /// non-empty span inside the text and overlaps no earlier link.
    /// </summary>
    public static LinkProblem? FindFirstLinkProblem(
        string text,
        IReadOnlyList<IngredientLink> links,
        IReadOnlySet<Guid> knownLines
    )
    {
        for (var i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (!knownLines.Contains(link.LineId))
                return new(i, "lineId", "is not a line of this recipe");
            if (link.Start < 0 || link.Start > text.Length)
                return new(i, "start", "is outside the step's text");
            if (link.Length < 1)
                return new(i, "length", "must be at least 1");
            if (link.Length > text.Length - link.Start)
                return new(i, "length", "runs past the end of the step's text");
            for (var earlier = 0; earlier < i; earlier++)
                if (
                    link.Start < links[earlier].Start + links[earlier].Length
                    && links[earlier].Start < link.Start + link.Length
                )
                    return new(i, "start", "overlaps another link of the step");
        }
        return null;
    }
}
