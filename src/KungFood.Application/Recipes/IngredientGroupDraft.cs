namespace KungFood.Application.Recipes;

public sealed record IngredientGroupDraft(string? Name, IReadOnlyList<IngredientLineDraft> Lines);
