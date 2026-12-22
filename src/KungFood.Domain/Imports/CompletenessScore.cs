namespace KungFood.Domain.Imports;

/// <summary>
/// Which of the four parts of a recipe an extraction found: a name, at least two ingredients, at least one step and an
/// image. A poor one sends the page on to the model fallback; a missing image alone does not.
/// </summary>
public sealed record CompletenessScore(
    bool HasName,
    bool HasIngredients,
    bool HasSteps,
    bool HasImage
)
{
    public const int MinimumIngredients = 2;

    public int Parts =>
        new[] { HasName, HasIngredients, HasSteps, HasImage }.Count(present => present);

    public bool IsGoodEnough => HasName && HasIngredients && HasSteps;

    public static CompletenessScore Assess(ExtractedRecipe recipe) =>
        new(
            !string.IsNullOrWhiteSpace(recipe.Title),
            recipe.Ingredients.Count(line => !string.IsNullOrWhiteSpace(line))
                >= MinimumIngredients,
            recipe.Steps.Any(step => !string.IsNullOrWhiteSpace(step)),
            !string.IsNullOrWhiteSpace(recipe.ImageUrl)
        );
}
