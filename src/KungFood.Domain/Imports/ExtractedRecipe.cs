namespace KungFood.Domain.Imports;

/// <summary>
/// What a page's structured data says about its recipe, with the author's wording kept: only entities, tags and
/// whitespace are cleaned. Ingredient lines are the page's strings in order; structured data has no groups.
/// </summary>
public sealed record ExtractedRecipe
{
    private IReadOnlyList<ExtractedIngredientGroup>? ingredientGroups;

    public string? Title { get; init; }

    public IReadOnlyList<string> Ingredients { get; init; } = [];

    /// <summary>
    /// The same lines under the headings the page's recipe plugin gives them. Without recovered groups, one unnamed
    /// group holds every line.
    /// </summary>
    public IReadOnlyList<ExtractedIngredientGroup> IngredientGroups
    {
        get => ingredientGroups ?? (Ingredients.Count == 0 ? [] : [new(null, Ingredients)]);
        init => ingredientGroups = value;
    }

    public IReadOnlyList<ExtractedStepSection> StepSections { get; init; } = [];

    /// <summary>Tips the page gives beside its steps.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    public string? Yield { get; init; }

    public TimeSpan? PrepTime { get; init; }

    public TimeSpan? CookTime { get; init; }

    public TimeSpan? TotalTime { get; init; }

    public string? ImageUrl { get; init; }

    public string? Author { get; init; }

    /// <summary>The page's canonical link, else the recipe's own url, else the address the page was read from.</summary>
    public string? SourceUrl { get; init; }

    public string? Description { get; init; }

    /// <summary>True when pasted text had no ingredients or method heading: its text after the title line is one step for a member to sort by hand.</summary>
    public bool Unsplit { get; init; }

    public required ExtractedMethod Method { get; init; }

    public IEnumerable<string> Steps => StepSections.SelectMany(section => section.Steps);
}
