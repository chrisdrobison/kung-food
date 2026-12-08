namespace KungFood.DataSources.Postgres.Recipes;

internal sealed record RecipeSnapshot(
    string Title,
    DateTimeOffset CreatedAt,
    List<IngredientGroupSnapshot> IngredientGroups,
    List<StepGroupSnapshot> StepGroups
);
