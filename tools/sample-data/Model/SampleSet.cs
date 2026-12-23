namespace KungFood.SampleData.Model;

public sealed record SampleSet(
    IReadOnlyList<RecipeData> Recipes,
    HouseholdsData Households,
    string PhotoFolder
);
