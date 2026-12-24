namespace KungFood.Domain.Imports;

/// <summary>
/// The recipe an import read from its page, kept for a person to review. It is a pure function of the extracted recipe:
/// the page's lines, steps and notes are carried in their order and never reworded, merged or dropped.
/// </summary>
public sealed record ImportDraft
{
    public string? Title { get; init; }

    public IReadOnlyList<ImportDraftIngredientGroup> IngredientGroups { get; init; } = [];

    public IReadOnlyList<ImportDraftStepGroup> StepGroups { get; init; } = [];

    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Tags the page's keywords, category and cuisine offer, read by code (<see cref="Recipes.RecipeTags.Suggest"/>); a member keeps or removes them at review.</summary>
    public IReadOnlyList<string> SuggestedTags { get; init; } = [];

    public string? Yield { get; init; }

    public TimeSpan? PrepTime { get; init; }

    public TimeSpan? CookTime { get; init; }

    public TimeSpan? TotalTime { get; init; }

    public string? ImageUrl { get; init; }

    public string? Author { get; init; }

    public string? SourceUrl { get; init; }

    /// <summary>The parts a model filled in from the page's text because the structured data lacked them.</summary>
    public AiFilledParts AiFilled { get; init; } = AiFilledParts.None;

    /// <summary>The models whose answers were kept in this draft, in the order they were used.</summary>
    public IReadOnlyList<string> AiModels { get; init; } = [];

    /// <summary>The recipes the household already had when the draft was made that this import looks like, strongest first. A snapshot: a listed recipe may be gone since.</summary>
    public IReadOnlyList<ImportDuplicate> Duplicates { get; init; } = [];

    /// <summary>True when anything in the draft came from a model, which the review screen says before the member saves.</summary>
    public bool HasAiMarks =>
        AiFilled.Any || IngredientGroups.Any(group => group.Lines.Any(line => line.SuggestedByAi));

    /// <summary>How many lines the review marks as to check: unsure, doubtful or suggested by AI, each line counted once.</summary>
    public int LinesToCheck =>
        IngredientGroups
            .SelectMany(group => group.Lines)
            .Count(line => line.Unsure || line.Doubtful || line.SuggestedByAi);

    /// <summary>True when pasted text could not be split into ingredients and steps: its text is one step to be sorted by hand.</summary>
    public bool Unsplit { get; init; }

    public required ExtractionSource Method { get; init; }

    public required CompletenessScore Completeness { get; init; }

    /// <summary>The draft of an extracted recipe, or null when it has no title, no ingredient and no step: nothing to review.</summary>
    public static ImportDraft? From(ExtractedRecipe recipe)
    {
        if (
            string.IsNullOrWhiteSpace(recipe.Title)
            && recipe.Ingredients.Count == 0
            && !recipe.Steps.Any()
        )
            return null;

        return new ImportDraft
        {
            Title = recipe.Title,
            IngredientGroups =
            [
                .. recipe
                    .IngredientGroups.Where(group => group.Lines.Count > 0)
                    .Select(group => new ImportDraftIngredientGroup(
                        group.Name,
                        [.. group.Lines.Select(ImportDraftLine.From)]
                    )),
            ],
            StepGroups =
            [
                .. recipe.StepSections.Select(section => new ImportDraftStepGroup(
                    section.Name,
                    [.. section.Steps]
                )),
            ],
            Notes = [.. recipe.Notes],
            SuggestedTags = Recipes.RecipeTags.Suggest(
                recipe.Title,
                recipe.Keywords,
                recipe.Categories,
                recipe.Cuisines
            ),
            Yield = recipe.Yield,
            PrepTime = recipe.PrepTime,
            CookTime = recipe.CookTime,
            TotalTime = recipe.TotalTime,
            ImageUrl = recipe.ImageUrl,
            Author = recipe.Author,
            SourceUrl = recipe.SourceUrl,
            Method = recipe.Method,
            Unsplit = recipe.Unsplit,
            Completeness = CompletenessScore.Assess(recipe),
        };
    }
}
