namespace KungFood.Application.Recipes;

/// <param name="Id">On an update, the id of an existing ingredient group of the recipe to keep; null for a new group.</param>
public sealed record IngredientGroupInput(
    string? Name,
    IReadOnlyList<IngredientLineInput> Lines,
    Guid? Id = null
);
