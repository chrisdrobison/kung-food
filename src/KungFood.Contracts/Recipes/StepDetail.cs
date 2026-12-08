namespace KungFood.Contracts;

/// <param name="Id">The step's id.</param>
/// <param name="Text">What to do.</param>
/// <param name="Links">The linked ingredient lines, ordered by start; empty when there are none.</param>
public sealed record StepDetail(Guid Id, string Text, IReadOnlyList<IngredientLinkDetail> Links);
