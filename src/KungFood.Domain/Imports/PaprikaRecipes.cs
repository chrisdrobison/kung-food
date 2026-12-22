using System.Text;

namespace KungFood.Domain.Imports;

/// <summary>Turns a Paprika recipe into an extracted recipe.</summary>
public static class PaprikaRecipes
{
    public static ExtractedRecipe ToExtracted(PaprikaRecipe recipe)
    {
        var steps = SplitSteps(recipe.Directions);
        var notes = new List<string>();
        notes.AddRange(SplitParagraphs(recipe.Description));
        notes.AddRange(SplitParagraphs(recipe.Notes));
        if (JoinIntoLine(recipe.Source) is { } source)
            notes.Add($"Source: {source}");
        if (JoinIntoLine(recipe.NutritionalInfo) is { } nutrition)
            notes.Add($"Nutrition: {nutrition}");

        return new ExtractedRecipe
        {
            Title = JoinIntoLine(recipe.Name),
            Ingredients = SplitNonBlankLines(recipe.Ingredients),
            StepSections = steps.Count == 0 ? [] : [new ExtractedStepSection(null, steps)],
            Notes = notes,
            Categories = [.. recipe.Categories],
            Yield = JoinIntoLine(recipe.Servings),
            PrepTime = PaprikaTimes.Parse(recipe.PrepTime),
            CookTime = PaprikaTimes.Parse(recipe.CookTime),
            TotalTime = PaprikaTimes.Parse(recipe.TotalTime),
            Author = JoinIntoLine(recipe.Source),
            SourceUrl = ParseSourceUrl(recipe)?.AbsoluteUri,
            Method = ExtractionSource.PaprikaFile,
        };
    }

    /// <summary>The recipe as the list of found recipes shows it; its text is the recipe as the chosen import's snapshot keeps it.</summary>
    public static FoundRecipe ToFoundRecipe(PaprikaRecipe recipe, int index)
    {
        var extracted = ToExtracted(recipe);
        var title = extracted.Title ?? "";
        return new FoundRecipe(
            index,
            title.Length > ImportRules.FileNameMaxLength
                ? title[..ImportRules.FileNameMaxLength]
                : title,
            extracted.Ingredients.Count,
            extracted.Steps.Count(),
            [.. extracted.Ingredients.Take(3)],
            Encoding.UTF8.GetString(recipe.ToBytes())
        );
    }

    /// <summary>The recipe's own web address when it is a usable one (absolute, http or https); null otherwise.</summary>
    public static Uri? ParseSourceUrl(PaprikaRecipe recipe) =>
        ImportRules.ParseSource(recipe.SourceUrl);

    /// <summary>The text with every kind of line ending made one, control characters dropped and each line trimmed.</summary>
    private static List<string> SplitTextLines(string? text)
    {
        var plain = new StringBuilder((text ?? "").Length);
        foreach (var c in text ?? "")
        {
            if (c is '\u2028' or '\u2029' or '\u0085' or '\r')
                plain.Append('\n');
            else if (c == '\t' || c == '\n' || !char.IsControl(c))
                plain.Append(c);
        }

        return [.. plain.ToString().Split('\n').Select(l => l.Trim())];
    }

    /// <summary>One string for a single-line field: its lines joined by spaces; null when nothing is left.</summary>
    private static string? JoinIntoLine(string? text)
    {
        var joined = string.Join(' ', SplitTextLines(text).Where(l => l.Length > 0));
        return joined.Length == 0 ? null : joined;
    }

    private static IReadOnlyList<string> SplitNonBlankLines(string? text) =>
        [.. SplitTextLines(text).Where(l => l.Length > 0)];

    /// <summary>Blank-line-separated paragraphs, each with its line breaks turned into spaces.</summary>
    private static List<string> SplitParagraphs(string? text)
    {
        var paragraphs = new List<string>();
        var current = new List<string>();
        foreach (var line in SplitTextLines(text))
        {
            if (line.Length > 0)
            {
                current.Add(line);
                continue;
            }

            Flush();
        }

        Flush();
        return paragraphs;

        void Flush()
        {
            if (current.Count > 0)
                paragraphs.Add(string.Join(' ', current));
            current.Clear();
        }
    }

    /// <summary>One step per paragraph; a text with no blank line at all is one step per line.</summary>
    private static List<string> SplitSteps(string? text)
    {
        var paragraphs = SplitParagraphs(text);
        return paragraphs.Count == 1 && SplitNonBlankLines(text).Count > 1
            ? [.. SplitNonBlankLines(text)]
            : paragraphs;
    }
}
