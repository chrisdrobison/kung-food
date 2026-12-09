using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>
/// Finds the recipes in text that holds several, from headings alone. A recipe starts at a title line that has its own
/// ingredients heading below it before the next title. It is conservative: unless every recipe it would cut out has a
/// title and ingredient lines, and at least two do, nothing is split. It never rewords the text, except that a numbering
/// such as "3." before a title is dropped, and it never throws.
/// </summary>
public static partial class RecipeSplitter
{
    public const int PreviewLines = 3;

    private const int TitleMaxLength = 100;
    private const int LinesSearchedForTitle = 4;

    [GeneratedRegex(@"^(?:recipe\s+)?\d{1,3}\s*[.):\-]\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Numbering();

    [GeneratedRegex(
        @"^(?:serves|servings|makes|yields?|prep|cook|total|time|source|author|by|difficulty|calories)\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex Metadata();

    [GeneratedRegex(@"^for\s+(?:the\s+)?\S", RegexOptions.IgnoreCase)]
    private static partial Regex ForGroup();

    [GeneratedRegex(@"^(?:page\s+)?\d{1,4}(?:\s*(?:of|/)\s*\d{1,4})?$", RegexOptions.IgnoreCase)]
    private static partial Regex PageNumber();

    [GeneratedRegex(
        @"^[\d½¼¾⅓⅔⅛\s/.\-]+\s*(?:cups?|tbsp|tsp|tablespoons?|teaspoons?|g|kg|ml|l|oz|lbs?|pounds?|ounces?|cloves?|pinch|cans?|sticks?|slices?)\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex QuantityLine();

    [GeneratedRegex(@"\.{2,}|…|\t")]
    private static partial Regex ContentsLeader();

    /// <summary>
    /// The recipes in the text, in order, when it holds two or more; an empty list when it holds one, none, or when its
    /// structure is too unclear to split. More than <see cref="ImportRules.MaxFoundRecipes"/> are still returned: the
    /// caller refuses them.
    /// </summary>
    public static IReadOnlyList<FoundRecipe> FindSeveral(string? text)
    {
        var lines = (text ?? "")
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace('\f', '\n')
            .Split('\n')
            .Select(line => line.Trim())
            .ToList();

        var headings = Enumerable
            .Range(0, lines.Count)
            .Where(i => PastedTextReader.IsHeading(lines[i]))
            .ToList();
        var ingredients = headings
            .Where(i => PastedTextReader.IsIngredientsHeading(lines[i]))
            .ToList();
        if (ingredients.Count < 2)
            return [];

        var starts = new List<(int Line, string Title)>();
        foreach (var heading in ingredients)
        {
            var next = headings.FirstOrDefault(h => h > heading, lines.Count);
            var hasLines = Enumerable
                .Range(heading + 1, next - heading - 1)
                .Any(i => lines[i].Length > 0);
            var floor = headings.LastOrDefault(h => h < heading, -1);
            if (hasLines && TitleAbove(lines, heading, floor) is { } title)
                starts.Add(title);
            else if (starts.Count == 0)
                return [];
        }
        if (starts.Count < 2)
            return [];

        var found = new List<FoundRecipe>();
        for (var k = 0; k < starts.Count; k++)
        {
            var end = k + 1 < starts.Count ? starts[k + 1].Line : lines.Count;
            var part = lines.Skip(starts[k].Line).Take(end - starts[k].Line).ToList();
            part[0] = starts[k].Title;
            var partText = string.Join('\n', part).Trim();
            var read = PastedTextReader.Read(partText);
            found.Add(
                new FoundRecipe(
                    k,
                    starts[k].Title,
                    read.Ingredients.Count,
                    read.StepSections.Sum(section => section.Steps.Count),
                    [.. read.Ingredients.Take(PreviewLines)],
                    partText
                )
            );
        }
        return found;
    }

    private static (int Line, string Title)? TitleAbove(List<string> lines, int heading, int floor)
    {
        var looked = 0;
        for (var i = heading - 1; i > floor && looked < LinesSearchedForTitle; i--)
        {
            if (lines[i].Length == 0 || PageNumber().IsMatch(lines[i]))
                continue;
            looked++;
            if (TitleOf(lines[i]) is { } title)
                return (i, title);
        }
        return null;
    }

    private static string? TitleOf(string line)
    {
        if (line.StartsWith('-') || line.StartsWith('*') || line.StartsWith('•'))
            return null;
        if (PastedTextReader.IsHeading(line) || ContentsLeader().IsMatch(line))
            return null;

        var plain = PastedTextReader.PlainOf(line);
        var title = Numbering().Replace(plain, "").Trim();
        if (title.Length is 0 or > TitleMaxLength || !title.Any(char.IsLetter))
            return null;
        if (".!?;,".Contains(title[^1]))
            return null;
        if (Metadata().IsMatch(title) || ForGroup().IsMatch(title) || QuantityLine().IsMatch(title))
            return null;
        return title;
    }
}
