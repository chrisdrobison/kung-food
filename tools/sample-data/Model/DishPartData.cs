namespace KungFood.SampleData.Model;

/// <summary>One choice for a slot of a dish: its words in the title, and the lines and tags it brings.</summary>
public sealed record DishPartData(
    string Words,
    IReadOnlyList<string> Tags,
    IReadOnlyList<IngredientLineData> Lines
);
