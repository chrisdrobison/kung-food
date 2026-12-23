namespace KungFood.SampleData.Model;

public sealed record RecipeData(
    string Key,
    string Household,
    string Title,
    YieldData? Yield,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<string>? Notes,
    string? Photo,
    IReadOnlyList<IngredientGroupData> Ingredients,
    IReadOnlyList<StepGroupData> Steps
);
