using System.Text;
using System.Text.RegularExpressions;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// Reads pasted text into an extracted recipe from its headings alone, in its own words. Text without headings comes back <see
/// cref="ExtractedRecipe.Unsplit"/>.
/// </summary>
public static partial class PastedTextReader
{
    private static readonly HashSet<string> IngredientHeadings = new(
        ["ingredients", "ingredient list", "what you need", "you will need", "you'll need"],
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly HashSet<string> MethodHeadings = new(
        ["method", "instructions", "directions", "steps", "preparation", "how to make it"],
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly HashSet<string> NotesHeadings = new(
        ["notes", "note", "tips", "tip", "notes and tips", "notes & tips", "cook's notes"],
        StringComparer.OrdinalIgnoreCase
    );

    [GeneratedRegex(@"^(?:[-*]\s+|•\s*)")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^for\s+(?:the\s+)?[^\d,;:]{1,60}$", RegexOptions.IgnoreCase)]
    private static partial Regex ForGroup();

    [GeneratedRegex(@"^(?:step\s*)?\d{1,3}\s*[.):](?:\s+(?<text>.*))?$", RegexOptions.IgnoreCase)]
    private static partial Regex Numbered();

    [GeneratedRegex(@"^step\s+\d{1,3}\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex StepOnly();

    private enum Part
    {
        Preamble,
        Ingredients,
        Method,
        Notes,
    }

    public static ExtractedRecipe Read(string? text)
    {
        var lines = (text ?? "")
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => line.Trim())
            .ToList();

        var parts = new Dictionary<Part, List<string>>
        {
            [Part.Preamble] = [],
            [Part.Ingredients] = [],
            [Part.Method] = [],
            [Part.Notes] = [],
        };
        var seen = new HashSet<Part>();
        var part = Part.Preamble;
        foreach (var line in lines)
        {
            if (ClassifyHeading(line) is { } heading)
            {
                part = heading;
                seen.Add(heading);
                continue;
            }
            parts[part].Add(line);
        }

        if (!seen.Contains(Part.Ingredients) && !seen.Contains(Part.Method))
            return ReadUnsplit(lines);

        var preamble = parts[Part.Preamble].Where(line => line.Length > 0).ToList();
        var groups = BuildIngredientGroups(parts[Part.Ingredients]);
        return new ExtractedRecipe
        {
            Title = preamble.Count > 0 ? StripMarks(preamble[0]).Text : null,
            Description = preamble.Count > 1 ? string.Join('\n', preamble.Skip(1)) : null,
            Ingredients = [.. groups.SelectMany(group => group.Lines)],
            IngredientGroups = groups,
            StepSections = BuildStepSections(parts[Part.Method]),
            Notes =
            [
                .. parts[Part.Notes]
                    .Where(line => line.Length > 0)
                    .Select(line => Bullet().Replace(line, "").Trim())
                    .Where(line => line.Length > 0),
            ],
            Method = ExtractionSource.PastedText,
        };
    }

    private static ExtractedRecipe ReadUnsplit(List<string> lines)
    {
        var first = lines.FindIndex(line => line.Length > 0);
        var title = first >= 0 ? StripMarks(lines[first]).Text : "";
        var rest = first >= 0 ? string.Join('\n', lines.Skip(first + 1)).Trim() : "";
        var hasTitle = title.Length is > 0 and <= RecipeRules.TitleMaxLength && rest.Length > 0;
        var block = hasTitle ? rest : string.Join('\n', lines).Trim();

        return new ExtractedRecipe
        {
            Title = hasTitle ? title : null,
            StepSections = block.Length > 0 ? [new ExtractedStepSection(null, [block])] : [],
            Unsplit = block.Length > 0,
            Method = ExtractionSource.PastedText,
        };
    }

    /// <summary>True when the line is an ingredients heading such as "Ingredients", "INGREDIENTS:" or "## Ingredients".</summary>
    public static bool IsIngredientsHeading(string line) =>
        ClassifyHeading(line.Trim()) == Part.Ingredients;

    /// <summary>True when the line is any heading this reader knows: ingredients, method or notes.</summary>
    public static bool IsHeading(string line) => ClassifyHeading(line.Trim()) is not null;

    /// <summary>The line without markdown heading marks, bold marks and trailing colons.</summary>
    public static string StripHeadingMarks(string line) => StripMarks(line).Text;

    private static Part? ClassifyHeading(string line)
    {
        var name = StripMarks(line).Text;
        if (name.Length == 0)
            return null;
        if (IngredientHeadings.Contains(name))
            return Part.Ingredients;
        if (MethodHeadings.Contains(name))
            return Part.Method;
        return NotesHeadings.Contains(name) ? Part.Notes : null;
    }

    /// <summary>Strips heading marks, bold marks and trailing colons; reports whether heading marks were there.</summary>
    private static (string Text, bool Marked) StripMarks(string line)
    {
        var text = line.Trim();
        var marked = text.StartsWith('#');
        text = text.TrimStart('#').Trim().TrimEnd(':').Trim();
        foreach (var bold in new[] { "**", "__" })
        {
            if (text.Length > 4 && text.StartsWith(bold) && text.EndsWith(bold))
                text = text[2..^2].Trim().TrimEnd(':').Trim();
        }
        return (text, marked);
    }

    private static List<ExtractedIngredientGroup> BuildIngredientGroups(List<string> lines)
    {
        var groups = new List<ExtractedIngredientGroup>();
        string? name = null;
        List<string> current = [];

        void CloseGroup()
        {
            if (current.Count > 0)
                groups.Add(new ExtractedIngredientGroup(name, current));
            current = [];
        }

        foreach (var line in lines.Where(line => line.Length > 0))
        {
            if (ReadSubHeading(line) is { } heading)
            {
                CloseGroup();
                name = heading;
                continue;
            }
            if (Bullet().Replace(line, "").Trim() is { Length: > 0 } ingredient)
                current.Add(ingredient);
        }
        CloseGroup();
        return groups;
    }

    private static string? ReadSubHeading(string line)
    {
        var (text, marked) = StripMarks(line);
        if (text.Length == 0 || Bullet().IsMatch(line))
            return null;
        if (marked || line.TrimEnd().EndsWith(':') || line.EndsWith(":**"))
            return text;
        return ForGroup().IsMatch(text) ? text : null;
    }

    private static List<ExtractedStepSection> BuildStepSections(List<string> lines)
    {
        var blankSeparated = false;
        var seenText = false;
        var pendingBlank = false;
        foreach (var line in lines)
        {
            if (line.Length == 0)
                pendingBlank |= seenText;
            else
            {
                blankSeparated |= pendingBlank;
                seenText = true;
                pendingBlank = false;
            }
        }
        var joins = blankSeparated || lines.Any(line => ReadNumberedStep(line) is not null);

        var sections = new List<ExtractedStepSection>();
        string? name = null;
        List<string> steps = [];
        StringBuilder? open = null;

        void Finish()
        {
            if (open is { Length: > 0 })
                steps.Add(open.ToString());
            open = null;
        }

        void CloseGroup()
        {
            Finish();
            if (steps.Count > 0)
                sections.Add(new ExtractedStepSection(name, steps));
            steps = [];
        }

        var closed = true;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                closed = true;
                continue;
            }
            if (line.StartsWith('#') && StripMarks(line).Text is { Length: > 0 } section)
            {
                CloseGroup();
                name = section;
                closed = true;
                continue;
            }

            var text = Bullet().Replace(line, "").Trim();
            if (ReadNumberedStep(text) is { } numbered)
            {
                Finish();
                open = new StringBuilder(numbered);
                closed = false;
            }
            else if (open is not null && joins && !closed)
                open.Append(open.Length > 0 ? " " : "").Append(text);
            else
            {
                Finish();
                open = new StringBuilder(text);
                closed = false;
            }
        }
        CloseGroup();
        return sections;
    }

    /// <summary>Reads the step text after a number such as "1." or "Step 3:"; null when unnumbered.</summary>
    private static string? ReadNumberedStep(string line)
    {
        var text = Bullet().Replace(line, "").Trim();
        if (StepOnly().IsMatch(text))
            return "";
        return Numbered().Match(text) is { Success: true } match
            ? match.Groups["text"].Value.Trim()
            : null;
    }
}
