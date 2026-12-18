namespace KungFood.Domain.Pantry;

/// <summary>What the pantry says of one ingredient line of a recipe. <paramref name="Substitute"/> says how, on a <see cref="LineFit.Substitute"/> line.</summary>
public sealed record RecipeLineFit(
    Guid LineId,
    LineFit Fit,
    string? Substitute,
    IReadOnlyList<string> Similar
);
