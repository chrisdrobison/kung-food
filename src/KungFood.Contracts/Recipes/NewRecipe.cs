namespace KungFood.Contracts;

/// <summary>A recipe to create, already split into its structured parts.</summary>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
public sealed record NewRecipe(
    string? Title,
    IReadOnlyList<NewIngredientGroup>? IngredientGroups,
    IReadOnlyList<NewStepGroup>? StepGroups
);
