namespace KungFood.Contracts;

/// <summary>What the pantry says of one ingredient line.</summary>
/// <param name="LineId">The ingredient line's id.</param>
/// <param name="Fit">On hand, to buy, staple or unrecognised.</param>
public sealed record RecipeLineFitDetail(Guid LineId, LineFit Fit);
