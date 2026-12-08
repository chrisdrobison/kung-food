namespace KungFood.Contracts;

/// <summary>A span of a step's text that links an ingredient line. Name the line by exactly one of <c>lineId</c> and <c>lineRef</c>.</summary>
/// <param name="LineId">The id of a line of this recipe as it will be after the save. A line the same request removes, or a line of another recipe, is refused.</param>
/// <param name="LineRef">The <c>ref</c> of a line in the same request, for a line that has no id yet.</param>
/// <param name="Start">Where the span starts, in UTF-16 code units of the step's text.</param>
/// <param name="Length">How many code units the span covers, at least 1. Spans of one step may not overlap.</param>
public sealed record StepLinkRequest(Guid? LineId, string? LineRef, int? Start, int? Length);
