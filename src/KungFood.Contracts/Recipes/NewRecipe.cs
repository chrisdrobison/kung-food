namespace KungFood.Contracts;

/// <summary>A recipe to create, already split into its structured parts.</summary>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
/// <param name="ImportId">The import this recipe is saved from. The recipe is made from the parts sent, not from the import's stored draft, and carries the import's provenance. The import must be the household's, drafted and not yet saved.</param>
/// <param name="AiReviewed">True when the member confirmed the parts of the import's draft that a model filled in. Needed when the import's draft says <c>needsAiReview</c>; without it the save is refused.</param>
/// <param name="KeepPhoto">With an import id: whether to keep the copy of the page's photo the import holds as the recipe's photo. Omitted means true. When false, or when the import holds no copy yet, the recipe is saved without a photo and the import's copy is removed.</param>
public sealed record NewRecipe(
    string? Title,
    IReadOnlyList<NewIngredientGroup>? IngredientGroups,
    IReadOnlyList<NewStepGroup>? StepGroups,
    Guid? ImportId = null,
    bool? AiReviewed = null,
    bool? KeepPhoto = null
);
