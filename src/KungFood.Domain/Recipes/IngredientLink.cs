namespace KungFood.Domain.Recipes;

/// <summary>
/// A span of a step's text that points at one ingredient line of the same recipe. <paramref name="Start"/> and
/// <paramref name="Length"/> count UTF-16 code units of the step's text.
/// </summary>
public sealed record IngredientLink(Guid LineId, int Start, int Length);
