using System.Text;
using System.Text.RegularExpressions;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// Reads pasted recipe text into an extracted recipe from its headings alone: the title is the first line, the lines under an
/// ingredients heading are ingredient lines and the lines under a method heading are steps. It never rewords, reorders or
/// invents, does no arithmetic, and never throws. Text with neither an ingredients nor a method heading comes back
/// <see cref="ExtractedRecipe.Unsplit"/>: the title line, if there is one, and the rest as a single step.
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
            if (Heading(line) is { } heading)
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
        var groups = IngredientGroups(parts[Part.Ingredients]);
        return new ExtractedRecipe
        {
            Title = preamble.Count > 0 ? Plain(preamble[0]).Text : null,
            Description = preamble.Count > 1 ? string.Join('\n', preamble.Skip(1)) : null,
            Ingredients = [.. groups.SelectMany(group => group.Lines)],
            IngredientGroups = groups,
            StepSections = StepSections(parts[Part.Method]),
            Notes =
            [
                .. parts[Part.Notes]
                    .Where(line => line.Length > 0)
                    .Select(line => Bullet().Replace(line, "").Trim())
                    .Where(line => line.Length > 0),
            ],
            Method = ExtractedMethod.PastedText,
        };
    }

    private static ExtractedRecipe ReadUnsplit(List<string> lines)
    {
        var first = lines.FindIndex(line => line.Length > 0);
        var title = first >= 0 ? Plain(lines[first]).Text : "";
        var rest = first >= 0 ? string.Join('\n', lines.Skip(first + 1)).Trim() : "";
        var hasTitle = title.Length is > 0 and <= RecipeRules.TitleMaxLength && rest.Length > 0;
        var block = hasTitle ? rest : string.Join('\n', lines).Trim();

        return new ExtractedRecipe
        {
            Title = hasTitle ? title : null,
            StepSections = block.Length > 0 ? [new ExtractedStepSection(null, [block])] : [],
            Unsplit = block.Length > 0,
            Method = ExtractedMethod.PastedText,
        };
    }

    /// <summary>True when the line is an ingredients heading such as "Ingredients", "INGREDIENTS:" or "## Ingredients".</summary>
    public static bool IsIngredientsHeading(string line) =>
        Heading(line.Trim()) == Part.Ingredients;

    /// <summary>True when the line is any heading this reader knows: ingredients, method or notes.</summary>
    public static bool IsHeading(string line) => Heading(line.Trim()) is not null;

    /// <summary>The line without markdown heading marks, bold marks and trailing colons.</summary>
    public static string PlainOf(string line) => Plain(line).Text;

    private static Part? Heading(string line)
    {
        var name = Plain(line).Text;
        if (name.Length == 0)
            return null;
        if (IngredientHeadings.Contains(name))
            return Part.Ingredients;
        if (MethodHeadings.Contains(name))
            return Part.Method;
        return NotesHeadings.Contains(name) ? Part.Notes : null;
    }

    // A line without markdown heading marks, bold marks and trailing colons, and whether it had heading marks.
    private static (string Text, bool Marked) Plain(string line)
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

    private static List<ExtractedIngredientGroup> IngredientGroups(List<string> lines)
    {
        var groups = new List<ExtractedIngredientGroup>();
        string? name = null;
        List<string> current = [];

        void Close()
        {
            if (current.Count > 0)
                groups.Add(new ExtractedIngredientGroup(name, current));
            current = [];
        }

        foreach (var line in lines.Where(line => line.Length > 0))
        {
            if (SubHeading(line) is { } heading)
            {
                Close();
                name = heading;
                continue;
            }
            if (Bullet().Replace(line, "").Trim() is { Length: > 0 } ingredient)
                current.Add(ingredient);
        }
        Close();
        return groups;
    }

    private static string? SubHeading(string line)
    {
        var (text, marked) = Plain(line);
        if (text.Length == 0 || Bullet().IsMatch(line))
            return null;
        if (marked || line.TrimEnd().EndsWith(':') || line.EndsWith(":**"))
            return text;
        return ForGroup().IsMatch(text) ? text : null;
    }

    private static List<ExtractedStepSection> StepSections(List<string> lines)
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
        var joins = blankSeparated || lines.Any(line => Number(line) is not null);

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

        void Close()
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
            if (line.StartsWith('#') && Plain(line).Text is { Length: > 0 } section)
            {
                Close();
                name = section;
                closed = true;
                continue;
            }

            var text = Bullet().Replace(line, "").Trim();
            if (Number(text) is { } numbered)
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
        Close();
        return sections;
    }

    // The step text after a leading number such as "1.", "2)" or "Step 3:" (empty for a bare "Step 3"), or null when the line has none.
    private static string? Number(string line)
    {
        var text = Bullet().Replace(line, "").Trim();
        if (StepOnly().IsMatch(text))
            return "";
        return Numbered().Match(text) is { Success: true } match
            ? match.Groups["text"].Value.Trim()
            : null;
    }
}
