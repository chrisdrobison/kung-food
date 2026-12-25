namespace KungFood.SampleData.Model;

/// <summary>What a large household is generated from; its account refers to recipes as <c>recipe-1</c>, <c>recipe-2</c> and on.</summary>
public sealed record LargeHouseholdData(
    HouseholdData Account,
    IReadOnlyList<string> CookbookOccasions,
    IReadOnlyList<string> CookbookThemes,
    IReadOnlyList<string> CookNotes,
    IReadOnlyList<DishFamilyData> Families
);
