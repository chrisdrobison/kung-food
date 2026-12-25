namespace KungFood.SampleData.Model;

/// <summary>Parts that go with each other: any main, side and flavor makes a dish in any of the forms.</summary>
public sealed record DishFamilyData(
    IReadOnlyList<DishPartData> Mains,
    IReadOnlyList<DishPartData> Sides,
    IReadOnlyList<DishPartData> Flavors,
    IReadOnlyList<DishFormData> Forms
);
