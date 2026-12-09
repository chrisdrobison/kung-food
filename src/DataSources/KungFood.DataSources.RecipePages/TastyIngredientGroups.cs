using System.Text;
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
                yield return Groups(body);
        }
    }

    private static IReadOnlyList<PageIngredientGroup> Groups(IElement body)
    {
        var groups = new List<PageIngredientGroup>();
        string? heading = null;
        foreach (var child in body.Children)
        {
            if (child.LocalName == "p" && IsHeading(child))
                heading = PageIngredientGroup.NameFrom(child.TextContent);
            else if (child.LocalName is "ul" or "ol")
            {
                groups.Add(
                    new PageIngredientGroup(
                        heading,
                        [
                            .. child
                                .Children.Where(item => item.LocalName == "li")
                                .Select(Line)
                                .Where(line => line.Length > 0),
                        ]
                    )
                );
                heading = null;
            }
        }

        return groups;
    }

    private static bool IsHeading(IElement paragraph) =>
        paragraph.Children.Length == 1
        && paragraph.Children[0].LocalName is "strong" or "b"
        && TextCleaner.Clean(paragraph.TextContent)
            == TextCleaner.Clean(paragraph.Children[0].TextContent);

    private static string Line(IElement item)
    {
        var text = new StringBuilder();
        Append(item, text);

        return TextCleaner.Clean(text.ToString());
    }

    private static void Append(INode node, StringBuilder text)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child is IText run)
                text.Append(run.Data);
            else if (
                child is IElement element
                && !element.ClassList.Contains("tr-ingredient-checkbox-container")
            )
                Append(element, text);
        }
    }
}
