namespace KungFood.SampleData.Model;

/// <summary>A kind of dish, with <c>{main}</c>, <c>{side}</c> and <c>{flavor}</c> left open in its title and steps.</summary>
public sealed record DishFormData(
    string Title,
    string Section,
    YieldData Yield,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Photos,
    IReadOnlyList<IngredientLineData> Lines,
    IReadOnlyList<string> Steps
);
