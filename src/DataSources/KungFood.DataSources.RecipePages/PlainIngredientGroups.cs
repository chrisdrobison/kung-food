using AngleSharp.Dom;

namespace KungFood.DataSources.RecipePages;

/// <summary>
/// The lists of a page with no recipe plugin, as a site builder's rich text gives them. Any list on the page is offered;
/// matching the structured lines is what tells the ingredients from a menu or the method.
/// </summary>
internal static class PlainIngredientGroups
{
    public static IEnumerable<IReadOnlyList<PageIngredientGroup>> Read(IDocument document) =>
        document
            .QuerySelectorAll("ul, ol")
            .Select(list => list.ParentElement)
            .OfType<IElement>()
            .Distinct()
            .Where(parent => parent.Closest("li") is null)
            .Select(HeadedLists.ReadGroupsUnder);
}
