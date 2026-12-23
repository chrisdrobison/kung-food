namespace KungFood.SampleData.Model;

public sealed record IngredientGroupData(string? Name, IReadOnlyList<IngredientLineData> Lines);
