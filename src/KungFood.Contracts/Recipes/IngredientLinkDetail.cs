namespace KungFood.Contracts;

/// <summary>A span of a step's text that stands for an ingredient line of the same recipe.</summary>
/// <param name="LineId">The id of the linked ingredient line.</param>
/// <param name="Start">Where the span starts, in UTF-16 code units of the step's text (what JavaScript counts as string length).</param>
/// <param name="Length">How many code units the span covers.</param>
public sealed record IngredientLinkDetail(Guid LineId, int Start, int Length);
