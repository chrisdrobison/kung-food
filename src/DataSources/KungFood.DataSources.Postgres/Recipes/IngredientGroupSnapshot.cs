namespace KungFood.DataSources.Postgres.Recipes;

internal sealed record IngredientGroupSnapshot(
    Guid Id,
    string? Name,
    List<IngredientLineSnapshot> Lines
);
