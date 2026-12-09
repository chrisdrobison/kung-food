using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// Takes from a model's answer only the parts an extraction lacked, and only what the page's text says word for word.
/// A part the structured data gave is never replaced; anything the answer says that is not on the page is dropped.
/// </summary>
public static class GapFilling
{
    public const int MaxLines = 150;
    public const int MaxSteps = 150;

    /// <summary>The parts an extraction lacks: a title, any ingredient line, any step. A missing image alone is no gap.</summary>
    public static AiFilledParts Missing(ExtractedRecipe? recipe)
    {
        if (recipe is null)
            return new(true, true, true);

        var score = CompletenessScore.Of(recipe);
        return new(
            !score.HasName,
            !recipe.Ingredients.Any(line => !string.IsNullOrWhiteSpace(line)),
            recipe.Unsplit || !score.HasSteps
        );
    }

    /// <param name="recipe">What the structured data gave, or null when the page had none.</param>
    /// <param name="readableText">The text that was sent to the model.</param>
    /// <param name="pageUrl">Where the page came from, kept as the draft's source when there was no extraction.</param>
    public static GapFill Apply(
        ExtractedRecipe? recipe,
        PageGapsAnswer answer,
        string readableText,
        Uri? pageUrl
    )
    {
        var missing = Missing(recipe);
        var filled = recipe
            ?? new ExtractedRecipe
            {
                Method = ExtractedMethod.PageText,
                SourceUrl = pageUrl?.AbsoluteUri,
            };
        var text = ReadableText.Normalise(readableText);
        var title = false;
        var ingredients = false;
        var steps = false;

        if (
            missing.Title
            && Quoted(answer.Title, RecipeRules.TitleMaxLength, text) is { } quotedTitle
        )
        {
            filled = filled with { Title = quotedTitle };
            title = true;
        }

        if (missing.Ingredients)
        {
            var lines = Quotes(answer.Ingredients, RecipeRules.LineTextMaxLength, MaxLines, text);
            if (lines.Count > 0)
            {
                filled = filled with { Ingredients = lines };
                ingredients = true;
            }
        }

        if (missing.Steps)
        {
            var found = Quotes(answer.Steps, RecipeRules.StepTextMaxLength, MaxSteps, text);
            if (found.Count > 0)
            {
                filled = filled with
                {
                    StepSections = [new ExtractedStepSection(null, found)],
                    Unsplit = false,
                };
                steps = true;
            }
        }

        var parts = new AiFilledParts(title, ingredients, steps);
        if (
            parts.Any
            && missing is { Title: true, Ingredients: true, Steps: true }
            && filled.Method is not (ExtractedMethod.PastedText or ExtractedMethod.DocumentText)
        )
            filled = filled with { Method = ExtractedMethod.PageText };

        return new GapFill(filled, parts);
    }

    private static List<string> Quotes(
        IReadOnlyList<string>? quoted,
        int maxLength,
        int maxCount,
        string text
    ) =>
        [
            .. (quoted ?? [])
                .Select(part => Quoted(part, maxLength, text))
                .OfType<string>()
                .Take(maxCount),
        ];

    private static string? Quoted(string? part, int maxLength, string text) =>
        part is not null
        && ReadableText.Tidy(part) is { Length: > 0 } tidy
        && tidy.Length <= maxLength
        && tidy.Any(char.IsLetterOrDigit)
        && ReadableText.Contains(text, tidy)
            ? tidy
            : null;
}
