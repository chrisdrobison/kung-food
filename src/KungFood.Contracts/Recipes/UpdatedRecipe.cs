namespace KungFood.Contracts;

/// <summary>What a recipe becomes: its title, groups, lines and steps in full, in the order given. Whatever is left out is removed, the yield, times and notes included.</summary>
/// <param name="Version">The version of the recipe this edit started from. A recipe changed since then is refused. Required.</param>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
/// <param name="Yield">What the recipe makes. Omitted means none. A yield with neither amount nor unit is none.</param>
/// <param name="PrepMinutes">Preparation time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="CookMinutes">Cooking time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="TotalMinutes">Total time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="Notes">Plain-text notes in order, at most 20 of up to 2000 characters each after trimming; empty ones are dropped. Omitted means none.</param>
/// <param name="Tags">Tags in order, at most 20 of 1 to 40 characters each after trimming and collapsing inner whitespace; empty ones are dropped. No comma or control character, and no two that differ only in case or accents. Omitted means none.</param>
public sealed record UpdatedRecipe(
    int? Version,
    string? Title,
    IReadOnlyList<UpdatedIngredientGroup>? IngredientGroups,
    IReadOnlyList<UpdatedStepGroup>? StepGroups,
    YieldDetail? Yield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    IReadOnlyList<string>? Notes = null,
    IReadOnlyList<string>? Tags = null
);
