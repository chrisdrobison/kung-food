namespace KungFood.Contracts;

/// <summary>Which parts of a recipe the page's data gave.</summary>
/// <param name="HasName">The page gave a title.</param>
/// <param name="HasIngredients">The page gave at least two ingredient lines.</param>
/// <param name="HasSteps">The page gave at least one step.</param>
/// <param name="HasImage">The page gave an image.</param>
public sealed record ImportDraftCompletenessDetail(
    bool HasName,
    bool HasIngredients,
    bool HasSteps,
    bool HasImage
);
