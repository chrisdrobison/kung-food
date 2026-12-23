namespace KungFood.SampleData.Model;

public sealed record ShoppingData(
    IReadOnlyList<string>? Recipes,
    IReadOnlyList<string>? Items,
    IReadOnlyList<string>? Checked
);
