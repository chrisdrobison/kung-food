using KungFood.Domain.Imports;
using KungFood.Domain.Text;

namespace KungFood.Domain.Recipes;

/// <summary>The rules for a recipe's tags: what a label may be and how a typed list becomes the one the recipe keeps.</summary>
public static class RecipeTags
{
    public const int LabelMaxLength = 40;
    public const int Max = 20;
    public const int FilterMax = 10;
    public const int SuggestedMax = 10;

    /// <summary>A typed label with its edges trimmed and inner whitespace (line breaks included) collapsed to single spaces; null when nothing is left.</summary>
    public static string? Clean(string? typed) => TextKey.Clean(typed);

    /// <summary>The labels cleaned, in order, with the empty ones dropped.</summary>
    public static IReadOnlyList<string> CleanAll(IEnumerable<string?>? typed) =>
        [.. (typed ?? []).Select(Clean).OfType<string>()];

    /// <summary>The first problem with a cleaned list of labels, or null.</summary>
    public static TagFault? FindFirstFault(IReadOnlyList<string> labels)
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
            if (!seen.Add(TagKey.BuildTagKey(labels[i])))
                return new(i, TagProblem.Duplicate);
        }
        return null;
    }

    /// <summary>What is wrong with a new name for a tag (blank, too long, a comma, a control character), or null. Repeating another tag is a merge, not a fault.</summary>
    public static TagProblem? FindNameFault(string? typed) =>
        Clean(typed) is { } label ? FindFirstFault([label])?.Problem : TagProblem.Blank;

    /// <summary>
    /// The tags after the one whose key is <paramref name="fromKey"/> becomes <paramref name="to"/>, in the same place. A recipe that already has
    /// a tag with the key of <paramref name="to"/> keeps that one, with its own spelling, and loses the old one. A recipe without the old tag is unchanged.
    /// </summary>
    public static IReadOnlyList<string> Rename(
        IReadOnlyList<string> tags,
        string fromKey,
        string to
    )
    {
        var toKey = TagKey.BuildTagKey(to);
        var merged = toKey != fromKey && tags.Any(tag => TagKey.BuildTagKey(tag) == toKey);
        return
        [
            .. tags.SelectMany(tag =>
                TagKey.BuildTagKey(tag) != fromKey ? [tag]
                : merged ? Array.Empty<string>()
                : [to]
            ),
        ];
    }

    /// <summary>
    /// <paramref name="tags"/> with <paramref name="labels"/> after them, in order, leaving out a label a tag already has (by key) or an earlier label has.
    /// Null when that would pass <see cref="Max"/> tags.
    /// </summary>
    public static IReadOnlyList<string>? Add(IReadOnlyList<string> tags, IEnumerable<string> labels)
    {
        var seen = tags.Select(TagKey.BuildTagKey).ToHashSet();
        var added = labels.Where(label => seen.Add(TagKey.BuildTagKey(label)));
        IReadOnlyList<string> all = [.. tags, .. added];
        return all.Count > Max ? null : all;
    }

    /// <summary>The keys of the labels, in order.</summary>
    public static IReadOnlyList<string> ToKeys(IEnumerable<string> labels) =>
        [.. labels.Select(TagKey.BuildTagKey)];

    /// <summary>
    /// The labels a page's structured data offers as tags: its keywords, then its categories, then its cuisines, each split at commas,
    /// cleaned, without a repeat (by key), without any empty, over <see cref="LabelMaxLength"/> or only repeating the title, at most <see cref="SuggestedMax"/>.
    /// </summary>
    public static IReadOnlyList<string> Suggest(
        string? title,
        IEnumerable<string> keywords,
        IEnumerable<string> categories,
        IEnumerable<string> cuisines
    )
    {
        var titleWords = ContentSimilarity.ExtractTitleWords(title);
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
                || RepeatsTitle(label, titleWords)
                || !seen.Add(TagKey.BuildTagKey(label))
            )
                continue;
            suggested.Add(label);
            if (suggested.Count == SuggestedMax)
                break;
        }
        return suggested;
    }

    /// <summary>Whether a label of several words only repeats words of the title.</summary>
    private static bool RepeatsTitle(string label, IReadOnlySet<string> titleWords) =>
        titleWords.Count > 1 && titleWords.SetEquals(ContentSimilarity.ExtractTitleWords(label));
}
