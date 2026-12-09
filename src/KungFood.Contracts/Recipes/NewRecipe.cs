namespace KungFood.Contracts;

/// <summary>A recipe to create, already split into its structured parts.</summary>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
/// <param name="ImportId">The import this recipe is saved from. The recipe is made from the parts sent, not from the import's stored draft, and carries the import's provenance. The import must be the household's, drafted and not yet saved.</param>
public sealed record NewRecipe(
    string? Title,
    IReadOnlyList<NewIngredientGroup>? IngredientGroups,
    IReadOnlyList<NewStepGroup>? StepGroups,
    Guid? ImportId = null
);
