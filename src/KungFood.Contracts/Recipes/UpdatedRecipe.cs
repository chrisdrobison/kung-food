namespace KungFood.Contracts;

/// <summary>What a recipe becomes: its title, groups, lines and steps in full, in the order given. Whatever is left out is removed.</summary>
/// <param name="Version">The version of the recipe this edit started from. A recipe changed since then is refused. Required.</param>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
public sealed record UpdatedRecipe(
    int? Version,
    string? Title,
    IReadOnlyList<UpdatedIngredientGroup>? IngredientGroups,
    IReadOnlyList<UpdatedStepGroup>? StepGroups
);
