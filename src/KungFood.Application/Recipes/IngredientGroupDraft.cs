namespace KungFood.Application.Recipes;

/// <param name="Id">On an update, the id of an existing ingredient group of the recipe to keep; null for a new group.</param>
public sealed record IngredientGroupDraft(
    string? Name,
    IReadOnlyList<IngredientLineDraft> Lines,
    Guid? Id = null
);
