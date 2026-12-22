using AngleSharp.Dom;

namespace KungFood.DataSources.RecipePages;

/// <summary>
/// The ingredient groups of a Tasty Recipes card: its body is a run of lists, each optionally preceded by a paragraph
/// holding only bold text, the group's heading.
/// </summary>
internal static class TastyIngredientGroups
{
    public static IEnumerable<IReadOnlyList<PageIngredientGroup>> Read(IDocument document)
    {
        foreach (var container in document.QuerySelectorAll(".tasty-recipes-ingredients"))
        {
            var body = container.QuerySelector(
                ":scope > .tasty-recipes-ingredients-body, :scope > div[data-tasty-recipes-customization]"
            );
            if (body is not null)
                yield return HeadedLists.ReadGroupsUnder(body);
        }
    }
}
