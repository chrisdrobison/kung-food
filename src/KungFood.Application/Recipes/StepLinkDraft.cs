namespace KungFood.Application.Recipes;

/// <summary>A span of a step's text that links an ingredient line. Names the line by exactly one of the two ids.</summary>
/// <param name="LineId">The id of a line of the recipe as it will be after the save.</param>
/// <param name="LineRef">The <see cref="IngredientLineDraft.Ref"/> of a line in the same request, for a line that has no id yet.</param>
/// <param name="Start">Where the span starts, in UTF-16 code units of the step's text.</param>
/// <param name="Length">How many code units the span covers.</param>
public sealed record StepLinkDraft(Guid? LineId, string? LineRef, int? Start, int? Length);
