using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// The groups of a model's answer that survive its check. A heading that fails it is dropped and its entries kept, without
/// a name; a group with no entry left is dropped with its heading; neighbours without a name are one group.
/// </summary>
internal static class QuotedGroups
{
    private static readonly char[] HeadingEdges = [' ', ':', '：', '\u200B', '\u200D', '\uFEFF'];

    /// <param name="quoted">An entry as it is kept, or null when it fails the check, given its longest length.</param>
    public static IReadOnlyList<(string? Heading, IReadOnlyList<string> Entries)> KeepQuotedGroups(
        IEnumerable<(string? Heading, IReadOnlyList<string>? Entries)> groups,
        int maxLength,
        int maxEntries,
        Func<string?, int, string?> quoted
    )
    {
        var kept = new List<(string? Heading, List<string> Entries)>();
        var left = maxEntries;
        foreach (var group in groups)
        {
            var entries = (group.Entries ?? [])
                .Select(entry => quoted(entry, maxLength))
                .OfType<string>()
                .Take(left)
                .ToList();
            if (entries.Count == 0)
                continue;

            left -= entries.Count;
            var heading = quoted(
                PastedTextReader.StripHeadingMarks((group.Heading ?? "").Trim(HeadingEdges)),
                RecipeRules.GroupNameMaxLength
            );
            if (heading is null && kept.Count > 0 && kept[^1].Heading is null)
                kept[^1].Entries.AddRange(entries);
            else
                kept.Add((heading, entries));
        }

        return [.. kept.Select(group => (group.Heading, (IReadOnlyList<string>)group.Entries))];
    }
}
