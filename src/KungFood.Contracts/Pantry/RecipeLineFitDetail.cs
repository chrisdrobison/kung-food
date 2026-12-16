namespace KungFood.Contracts;

/// <summary>What the pantry says of one ingredient line.</summary>
/// <param name="LineId">The ingredient line's id.</param>
/// <param name="Fit">On hand, to buy, substitute, staple or unrecognised.</param>
/// <param name="Substitute">The sentences saying how to use the substitute; null unless <paramref name="Fit"/> is substitute.</param>
public sealed record RecipeLineFitDetail(Guid LineId, LineFit Fit, string? Substitute);
