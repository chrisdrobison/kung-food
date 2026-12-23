using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public sealed record EaterData(
    string Name,
    IReadOnlyList<DietaryFlag>? DietaryFlags,
    IReadOnlyList<EaterFoodData>? Foods
);
