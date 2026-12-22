using AngleSharp.Dom;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.RecipePages;

/// <summary>
/// Gives the structured ingredient lines the headings of the page's recipe plugin or plain lists. All or nothing: the page's lines must
/// be the structured lines, in the same order and number, or no grouping is recovered.
/// </summary>
internal static class IngredientGroupRecovery
{
    public static IReadOnlyList<ExtractedIngredientGroup>? Recover(
        IDocument document,
        IReadOnlyList<string> ingredients
    )
    {
        if (ingredients.Count == 0)
            return null;

        foreach (
            var candidate in WprmIngredientGroups
                .Read(document)
                .Concat(TastyIngredientGroups.Read(document))
                .Concat(PlainIngredientGroups.Read(document))
        )
            if (Assign(candidate, ingredients) is { } groups)
                return groups;

        return null;
    }

    private static IReadOnlyList<ExtractedIngredientGroup>? Assign(
        IReadOnlyList<PageIngredientGroup> candidate,
        IReadOnlyList<string> ingredients
    )
    {
        var groups = candidate.Where(group => group.Lines.Count > 0).ToList();
        var lines = groups.SelectMany(group => group.Lines).ToList();
        if (
            lines.Count != ingredients.Count
            || !lines.Zip(ingredients).All(pair => SameLine(pair.First, pair.Second))
            || (groups.Count == 1 && groups[0].Name is null)
        )
            return null;

        var next = 0;
        var result = new List<ExtractedIngredientGroup>();
        foreach (var group in groups)
        {
            result.Add(new(group.Name, [.. ingredients.Skip(next).Take(group.Lines.Count)]));
            next += group.Lines.Count;
        }

        return result;
    }

    private static bool SameLine(string pageLine, string structuredLine) =>
        string.Equals(
            NormalizeDashes(pageLine),
            NormalizeDashes(structuredLine),
            StringComparison.OrdinalIgnoreCase
        );

    /// <summary>Replaces en dashes with hyphens, as a page and its JSON-LD can differ.</summary>
    private static string NormalizeDashes(string line) => line.Replace('–', '-');
}
