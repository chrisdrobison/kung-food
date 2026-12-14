using System.Text;

namespace KungFood.Domain.Imports;

/// <summary>Turns a Paprika recipe into the extracted recipe every source gives the draft, in code and with no model. See ADR 0067.</summary>
public static class PaprikaRecipes
{
    public static ExtractedRecipe ToExtracted(PaprikaRecipe recipe)
    {
        var steps = Steps(recipe.Directions);
        var notes = new List<string>();
        notes.AddRange(Paragraphs(recipe.Description));
        notes.AddRange(Paragraphs(recipe.Notes));
        if (Line(recipe.Source) is { } source)
            notes.Add($"Source: {source}");
        if (Line(recipe.NutritionalInfo) is { } nutrition)
            notes.Add($"Nutrition: {nutrition}");

        return new ExtractedRecipe
        {
            Title = Line(recipe.Name),
            Ingredients = Lines(recipe.Ingredients),
            StepSections = steps.Count == 0 ? [] : [new ExtractedStepSection(null, steps)],
            Notes = notes,
            Categories = [.. recipe.Categories],
            Yield = Line(recipe.Servings),
            PrepTime = PaprikaTimes.Parse(recipe.PrepTime),
            CookTime = PaprikaTimes.Parse(recipe.CookTime),
            TotalTime = PaprikaTimes.Parse(recipe.TotalTime),
            Author = Line(recipe.Source),
            SourceUrl = SourceUrlOf(recipe)?.AbsoluteUri,
            Method = ExtractedMethod.PaprikaFile,
        };
    }

    /// <summary>The recipe as the list of found recipes shows it; its text is the recipe as the chosen import's snapshot keeps it.</summary>
    public static FoundRecipe Found(PaprikaRecipe recipe, int index)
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
    public static Uri? SourceUrlOf(PaprikaRecipe recipe) =>
        ImportRules.ParseSource(recipe.SourceUrl);

    /// <summary>The text with every kind of line ending made one, control characters dropped and each line trimmed.</summary>
    private static List<string> TextLines(string? text)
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
    private static string? Line(string? text)
    {
        var joined = string.Join(' ', TextLines(text).Where(l => l.Length > 0));
        return joined.Length == 0 ? null : joined;
    }

    private static IReadOnlyList<string> Lines(string? text) =>
        [.. TextLines(text).Where(l => l.Length > 0)];

    /// <summary>Blank-line-separated paragraphs, each with its line breaks turned into spaces.</summary>
    private static List<string> Paragraphs(string? text)
    {
        var paragraphs = new List<string>();
        var current = new List<string>();
        foreach (var line in TextLines(text))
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
    private static List<string> Steps(string? text)
    {
        var paragraphs = Paragraphs(text);
        return paragraphs.Count == 1 && Lines(text).Count > 1 ? [.. Lines(text)] : paragraphs;
    }
}
