using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// Turns a model's reading of a scan or photo into an extracted recipe. There is no text to check the answer against, so every
/// part it gave is marked as given by the model and the review screen marks it. Over-long parts are dropped, never cut.
/// </summary>
public static class ScanReading
{
    /// <summary>The recipe and the parts the model gave, or null when it read nothing.</summary>
    public static GapFill? Apply(ModelRecipeAnswer answer)
    {
        var title = Tidy(answer.Title, RecipeRules.TitleMaxLength);
        var lines = QuotedGroups.KeepQuotedGroups(
            (answer.Ingredients ?? []).Select(group => (group.Heading, group.Lines)),
            RecipeRules.LineTextMaxLength,
            GapFilling.MaxLines,
            Tidy
        );
        var steps = QuotedGroups.KeepQuotedGroups(
            (answer.Steps ?? []).Select(group => (group.Heading, group.Steps)),
            RecipeRules.StepTextMaxLength,
            GapFilling.MaxSteps,
            Tidy
        );
        if (title is null && lines.Count == 0 && steps.Count == 0)
            return null;

        return new GapFill(
            new ExtractedRecipe
            {
                Title = title,
                Ingredients = [.. lines.SelectMany(group => group.Entries)],
                IngredientGroups =
                [
                    .. lines.Select(group => new ExtractedIngredientGroup(
                        group.Heading,
                        group.Entries
                    )),
                ],
                StepSections =
                [
                    .. steps.Select(group => new ExtractedStepSection(
                        group.Heading,
                        group.Entries
                    )),
                ],
                Method = ExtractionSource.ImageRead,
            },
            new AiFilledParts(title is not null, lines.Count > 0, steps.Count > 0)
        );
    }

    private static string? Tidy(string? part, int maxLength) =>
        part is not null
        && ReadableText.Tidy(part) is { Length: > 0 } tidy
        && tidy.Length <= maxLength
        && tidy.Any(char.IsLetterOrDigit)
            ? tidy
            : null;
}
