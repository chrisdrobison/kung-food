namespace KungFood.Domain.Pantry;

/// <summary>What the pantry says of one ingredient line of a recipe.</summary>
public sealed record RecipeLineFit(Guid LineId, LineFit Fit);
