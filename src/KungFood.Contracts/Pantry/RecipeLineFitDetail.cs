namespace KungFood.Contracts;

/// <summary>What the pantry says of one ingredient line.</summary>
/// <param name="LineId">The ingredient line's id.</param>
/// <param name="Fit">On hand, to buy, substitute, staple or unrecognised.</param>
/// <param name="Substitute">The sentences saying how to use the substitute; null unless <paramref name="Fit"/> is substitute.</param>
/// <param name="Similar">The names of at most two foods on hand that are like the food to buy; empty unless <paramref name="Fit"/> is to buy. The line is still to buy.</param>
/// <param name="Low">Whether the line's food is on hand and no stock of it is have. Never set for a line an own item covers.</param>
public sealed record RecipeLineFitDetail(
    Guid LineId,
    LineFit Fit,
    string? Substitute,
    IReadOnlyList<string> Similar,
    bool Low
);
