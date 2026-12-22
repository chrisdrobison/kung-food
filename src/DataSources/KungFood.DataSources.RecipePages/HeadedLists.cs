using System.Text;
using AngleSharp.Dom;

namespace KungFood.DataSources.RecipePages;

/// <summary>The lists directly under an element, each headed by the paragraph of only bold text before it, if there is one.</summary>
internal static class HeadedLists
{
    public static IReadOnlyList<PageIngredientGroup> ReadGroupsUnder(IElement body)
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
                                .Select(ReadLine)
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

    private static string ReadLine(IElement item)
    {
        var text = new StringBuilder();
        var pending = new Stack<INode>([item]);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node is IText run)
                text.Append(run.Data);
            else if (
                node is IElement element
                && !element.ClassList.Contains("tr-ingredient-checkbox-container")
            )
                foreach (var child in element.ChildNodes.Reverse())
                    pending.Push(child);
        }

        return TextCleaner.Clean(text.ToString());
    }
}
