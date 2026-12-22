using AngleSharp.Dom;

namespace KungFood.DataSources.RecipePages;

/// <summary>
/// The ingredient groups of a WP Recipe Maker card: a group holds an optional heading and a list of lines, each of
/// amount, unit, name and notes spans. A site's JSON-LD joins the notes either bare or in parentheses, so each card
/// is offered both ways.
/// </summary>
internal static class WprmIngredientGroups
{
    private const string LineParts =
        ".wprm-recipe-ingredient-amount, .wprm-recipe-ingredient-unit, .wprm-recipe-ingredient-name";

    public static IEnumerable<IReadOnlyList<PageIngredientGroup>> Read(IDocument document)
    {
        foreach (var container in document.QuerySelectorAll(".wprm-recipe-ingredients-container"))
        foreach (var parenthesised in new[] { false, true })
            yield return
            [
                .. container
                    .QuerySelectorAll(".wprm-recipe-ingredient-group")
                    .Select(group => new PageIngredientGroup(
                        PageIngredientGroup.NameFrom(
                            group.QuerySelector(".wprm-recipe-group-name")?.TextContent
                        ),
                        [
                            .. group
                                .QuerySelectorAll("li.wprm-recipe-ingredient")
                                .Select(item => ReadLine(item, parenthesised))
                                .Where(line => line.Length > 0),
                        ]
                    )),
            ];
    }

    private static string ReadLine(IElement item, bool parenthesised)
    {
        var line = string.Join(
            ' ',
            item.QuerySelectorAll(LineParts)
                .Select(part => TextCleaner.Clean(part.TextContent))
                .Where(text => text.Length > 0)
        );
        var notes = TextCleaner.Clean(
            item.QuerySelector(".wprm-recipe-ingredient-notes")?.TextContent
        );

        return notes.Length == 0 ? line
            : parenthesised ? $"{line} ({notes})".Trim()
            : $"{line} {notes}".Trim();
    }
}
