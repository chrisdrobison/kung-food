namespace KungFood.Contracts;

/// <summary>A recipe to create, already split into its structured parts.</summary>
/// <param name="Title">The recipe's name, up to 200 characters.</param>
/// <param name="IngredientGroups">The ingredient groups in order. Omitted means none.</param>
/// <param name="StepGroups">The step groups in order. Omitted means none.</param>
/// <param name="ImportId">The import this recipe is saved from. The recipe is made from the parts sent, not from the import's stored draft, and carries the import's provenance. The import must be the household's, drafted and not yet saved.</param>
/// <param name="AiReviewed">True when the member confirmed the parts of the import's draft that a model filled in. Needed when the import's draft says <c>needsAiReview</c>; without it the save is refused.</param>
/// <param name="KeepPhoto">With an import id: whether to keep the copy of the page's photo the import holds as the recipe's photo. Omitted means true. When false, or when the import holds no copy yet, the recipe is saved without a photo and the import's copy is removed.</param>
/// <param name="Yield">What the recipe makes. Omitted means none. A yield with neither amount nor unit is none.</param>
/// <param name="PrepMinutes">Preparation time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="CookMinutes">Cooking time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="TotalMinutes">Total time, a whole number of minutes from 1 to 10080. Omitted means none.</param>
/// <param name="Notes">Plain-text notes in order, at most 20 of up to 2000 characters each after trimming; empty ones are dropped. Omitted means none.</param>
/// <param name="Tags">Tags in order, at most 20 of 1 to 40 characters each after trimming and collapsing inner whitespace; empty ones are dropped. No comma or control character, and no two that differ only in case or accents. Omitted means none.</param>
public sealed record NewRecipe(
    string? Title,
    IReadOnlyList<NewIngredientGroup>? IngredientGroups,
    IReadOnlyList<NewStepGroup>? StepGroups,
    Guid? ImportId = null,
    bool? AiReviewed = null,
    bool? KeepPhoto = null,
    YieldDetail? Yield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    IReadOnlyList<string>? Notes = null,
    IReadOnlyList<string>? Tags = null
);
