namespace KungFood.Application.Recipes;

/// <param name="Text">What to do.</param>
/// <param name="Id">On an update, the id of an existing step of the recipe to keep; null for a new step.</param>
/// <param name="Links">Spans of the text that link ingredient lines of the recipe; null means none.</param>
public sealed record StepDraft(
    string? Text,
    Guid? Id = null,
    IReadOnlyList<StepLinkDraft>? Links = null
);
