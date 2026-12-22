namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>A recipe's content as stored in a version; older versions lack some members.</summary>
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
