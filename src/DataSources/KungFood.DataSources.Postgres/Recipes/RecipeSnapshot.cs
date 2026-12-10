namespace KungFood.DataSources.Postgres.Recipes;

// The yield, times, notes and tags are absent from versions saved before they existed, and read back as none.
internal sealed record RecipeSnapshot(
    string Title,
    DateTimeOffset CreatedAt,
    List<IngredientGroupSnapshot> IngredientGroups,
    List<StepGroupSnapshot> StepGroups,
    YieldSnapshot? Yield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    List<string>? Notes = null,
    List<string>? Tags = null
);
