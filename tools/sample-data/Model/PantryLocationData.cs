namespace KungFood.SampleData.Model;

public sealed record PantryLocationData(string Location, IReadOnlyList<PantryFoodData> Foods);
