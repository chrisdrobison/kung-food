namespace KungFood.Contracts;

/// <param name="Id">The id of a step of this recipe, in any of its groups, to keep it. Omitted for a new step.</param>
/// <param name="Text">What to do, up to 5000 characters.</param>
/// <param name="Links">Spans of the text that link ingredient lines of this recipe. Omitted means none; a link is never dropped silently.</param>
public sealed record UpdatedStep(Guid? Id, string? Text, IReadOnlyList<StepLinkRequest>? Links);
