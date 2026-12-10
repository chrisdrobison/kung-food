using System.Text;

namespace KungFood.Domain.Recipes;

/// <summary>The rules for a recipe's tags: what a label may be and how a typed list becomes the one the recipe keeps.</summary>
public static class RecipeTags
{
    public const int LabelMaxLength = 40;
    public const int Max = 20;
    public const int FilterMax = 10;
    public const int SuggestedMax = 10;

    /// <summary>A typed label with its edges trimmed and inner whitespace (line breaks included) collapsed to single spaces; null when nothing is left.</summary>
    public static string? Clean(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
            return null;

        var label = new StringBuilder();
        var gap = false;
        foreach (var c in typed.Trim())
        {
            if (char.IsWhiteSpace(c))
                gap = true;
            else
            {
                if (gap)
                    label.Append(' ');
                gap = false;
                label.Append(c);
            }
        }
        return label.ToString();
    }

    /// <summary>The labels cleaned, in order, with the empty ones dropped.</summary>
    public static IReadOnlyList<string> CleanAll(IEnumerable<string?>? typed) =>
        [.. (typed ?? []).Select(Clean).OfType<string>()];

    /// <summary>The first problem with a cleaned list of labels, or null.</summary>
    public static TagFault? FirstFault(IReadOnlyList<string> labels)
    {
        if (labels.Count > Max)
            return new(null, TagProblem.TooMany);

        var seen = new HashSet<string>();
        for (var i = 0; i < labels.Count; i++)
        {
            if (labels[i].Length > LabelMaxLength)
                return new(i, TagProblem.TooLong);
            if (labels[i].Contains(','))
                return new(i, TagProblem.HasComma);
            if (labels[i].Any(char.IsControl))
                return new(i, TagProblem.HasControlCharacter);
            if (!seen.Add(TagKey.Of(labels[i])))
                return new(i, TagProblem.Duplicate);
        }
        return null;
    }

    /// <summary>The keys of the labels, in order.</summary>
    public static IReadOnlyList<string> Keys(IEnumerable<string> labels) =>
        [.. labels.Select(TagKey.Of)];

    /// <summary>
    /// The labels a page's structured data offers as tags: its keywords, then its categories, then its cuisines, each split at commas,
    /// cleaned, without a repeat (by key), without any empty or over <see cref="LabelMaxLength"/>, at most <see cref="SuggestedMax"/>.
    /// </summary>
    public static IReadOnlyList<string> Suggest(
        IEnumerable<string> keywords,
        IEnumerable<string> categories,
        IEnumerable<string> cuisines
    )
    {
        var seen = new HashSet<string>();
        var suggested = new List<string>();
        foreach (
            var label in keywords
                .Concat(categories)
                .Concat(cuisines)
                .SelectMany(text => text.Split(','))
                .Select(Clean)
                .OfType<string>()
        )
        {
            if (
                label.Length > LabelMaxLength
                || label.Any(char.IsControl)
                || !seen.Add(TagKey.Of(label))
            )
                continue;
            suggested.Add(label);
            if (suggested.Count == SuggestedMax)
                break;
        }
        return suggested;
    }
}
