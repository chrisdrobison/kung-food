namespace KungFood.Domain.Pantry;

/// <summary>What the pantry says of one ingredient line of a recipe. <paramref name="Substitute"/> says how, on a <see cref="LineFit.Substitute"/> line; <paramref name="Low"/> is set when the food on hand is nowhere more than low.</summary>
public sealed record RecipeLineFit(
    Guid LineId,
    LineFit Fit,
    string? Substitute,
    IReadOnlyList<string> Similar,
    bool Low = false
);
