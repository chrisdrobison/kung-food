namespace KungFood.Contracts;

/// <param name="Text">What to do, up to 5000 characters.</param>
/// <param name="Links">Spans of the text that link ingredient lines of this recipe, by <c>lineRef</c>. Omitted means none.</param>
public sealed record NewStep(string? Text, IReadOnlyList<StepLinkRequest>? Links);
