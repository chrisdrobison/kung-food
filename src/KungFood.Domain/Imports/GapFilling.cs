using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>
/// Takes from a model's answer only the parts an extraction lacked, and only what the page's text says word for word.
/// A part the structured data gave is replaced only when a member asks for it; anything the answer says that is not on the page is dropped.
/// </summary>
public static class GapFilling
{
    public const int MaxLines = 150;
    public const int MaxSteps = 150;

    /// <summary>The parts an extraction lacks: a title, any ingredient line, any step. A missing image alone is no gap.</summary>
    public static AiFilledParts FindMissingParts(ExtractedRecipe? recipe)
    {
        if (recipe is null)
            return new(true, true, true);

        var score = CompletenessScore.Assess(recipe);
        return new(
            !score.HasName,
            !recipe.Ingredients.Any(line => !string.IsNullOrWhiteSpace(line)),
            recipe.Unsplit || !score.HasSteps
        );
    }

    /// <param name="recipe">What the structured data gave, or null when the page had none.</param>
    /// <param name="readableText">The text that was sent to the model.</param>
    /// <param name="pageUrl">Where the page came from, kept as the draft's source when there was no extraction.</param>
    public static GapFill FillGaps(
        ExtractedRecipe? recipe,
        ModelRecipeAnswer answer,
        string readableText,
        Uri? pageUrl
    )
    {
        var missing = FindMissingParts(recipe);
        var filled = recipe
            ?? new ExtractedRecipe
            {
                Method = ExtractionSource.PageText,
                SourceUrl = pageUrl?.AbsoluteUri,
            };
        var text = ReadableText.Normalise(readableText);
        var title = false;
        var ingredients = false;
        var steps = false;
        string? Quote(string? part, int maxLength) => FindQuoted(part, maxLength, text);

        if (missing.Title && Quote(answer.Title, RecipeRules.TitleMaxLength) is { } quotedTitle)
        {
            filled = filled with { Title = quotedTitle };
            title = true;
        }

        if (missing.Ingredients)
        {
            var groups = QuotedGroups.KeepQuotedGroups(
                (answer.Ingredients ?? []).Select(group => (group.Heading, group.Lines)),
                RecipeRules.LineTextMaxLength,
                MaxLines,
                Quote
            );
            if (groups.Count > 0)
            {
                filled = filled with
                {
                    Ingredients = [.. groups.SelectMany(group => group.Entries)],
                    IngredientGroups =
                    [
                        .. groups.Select(group => new ExtractedIngredientGroup(
                            group.Heading,
                            group.Entries
                        )),
                    ],
                };
                ingredients = true;
            }
        }

        if (missing.Steps)
        {
            var groups = QuotedGroups.KeepQuotedGroups(
                (answer.Steps ?? []).Select(group => (group.Heading, group.Steps)),
                RecipeRules.StepTextMaxLength,
                MaxSteps,
                Quote
            );
            if (groups.Count > 0)
            {
                filled = filled with
                {
                    StepSections =
                    [
                        .. groups.Select(group => new ExtractedStepSection(
                            group.Heading,
                            group.Entries
                        )),
                    ],
                    Unsplit = false,
                };
                steps = true;
            }
        }

        var parts = new AiFilledParts(title, ingredients, steps);
        if (
            parts.Any
            && missing is { Title: true, Ingredients: true, Steps: true }
            && filled.Method is not (ExtractionSource.PastedText or ExtractionSource.DocumentText)
        )
            filled = filled with { Method = ExtractionSource.PageText };

        return new GapFill(filled, parts);
    }

    /// <summary>
    /// Takes the ingredients and the steps from the answer also where the extraction had them. A part the answer does not
    /// give keeps the extraction's, and a title the extraction had is kept.
    /// </summary>
    public static GapFill ReplaceIngredientsAndSteps(
        ExtractedRecipe? recipe,
        ModelRecipeAnswer answer,
        string readableText,
        Uri? pageUrl
    )
    {
        if (recipe is null)
            return FillGaps(null, answer, readableText, pageUrl);

        var fill = FillGaps(
            recipe with
            {
                Ingredients = [],
                IngredientGroups = [],
                StepSections = [],
                Unsplit = false,
            },
            answer,
            readableText,
            pageUrl
        );
        var read = fill.Recipe;
        if (!fill.Parts.Ingredients)
            read = read with
            {
                Ingredients = recipe.Ingredients,
                IngredientGroups = recipe.IngredientGroups,
            };
        if (!fill.Parts.Steps)
            read = read with { StepSections = recipe.StepSections, Unsplit = recipe.Unsplit };

        return fill with
        {
            Recipe = read,
        };
    }

    private static string? FindQuoted(string? part, int maxLength, string text) =>
        part is not null
        && ReadableText.Tidy(part) is { Length: > 0 } tidy
        && tidy.Length <= maxLength
        && tidy.Any(char.IsLetterOrDigit)
        && ReadableText.Contains(text, tidy)
            ? tidy
            : null;
}
