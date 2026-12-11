namespace KungFood.Contracts;

/// <summary>A food an eater does not eat.</summary>
/// <param name="Food">The catalogue food's id, such as `peanut`.</param>
/// <param name="Name">The food's name in the catalogue, or its id when the catalogue no longer has it.</param>
/// <param name="Kind">Why the eater does not eat it.</param>
public sealed record EaterFoodDetail(string Food, string Name, FoodExclusionKind Kind);
