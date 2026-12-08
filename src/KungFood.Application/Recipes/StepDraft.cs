namespace KungFood.Application.Recipes;

/// <param name="Text">What to do.</param>
/// <param name="Id">On an update, the id of an existing step of the recipe to keep; null for a new step.</param>
public sealed record StepDraft(string? Text, Guid? Id = null);
