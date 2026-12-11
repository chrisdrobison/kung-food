namespace KungFood.Domain.Eaters;

/// <summary>
/// A food of the catalogue an eater does not eat. <paramref name="FoodId"/> is the catalogue's id for the food, such as <c>peanut</c>.
/// It covers exactly that food: the catalogue has no groups, so "peanut" does not cover "peanut butter".
/// </summary>
public sealed record EaterFoodExclusion(string FoodId, FoodExclusionKind Kind)
{
    /// <summary>The food's name in the catalogue, set when an eater is read and never stored. The id when the catalogue no longer has the food.</summary>
    public string FoodName { get; init; } = FoodId;
}
