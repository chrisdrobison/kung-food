namespace KungFood.Contracts;

/// <summary>A food of the shared catalogue that an ingredient line is about.</summary>
/// <param name="Id">The food's stable id, such as `green-onion`.</param>
/// <param name="Name">The food's name.</param>
/// <param name="Category">The food's category, such as `Vegetable`.</param>
/// <param name="Aisle">The shop aisle the food is usually in, such as `Produce`.</param>
/// <param name="ScaleMode">How the food's amount behaves when the recipe is scaled.</param>
public sealed record KnownFoodDetail(
    string Id,
    string Name,
    string Category,
    string Aisle,
    KnownFoodScaleMode ScaleMode
);
