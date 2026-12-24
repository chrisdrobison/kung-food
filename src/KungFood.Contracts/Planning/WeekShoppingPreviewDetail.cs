namespace KungFood.Contracts;

/// <summary>The shopping list as it would be, which changes nothing.</summary>
/// <param name="List">The household's list with the meals and then the held recipe on it. Its `version` is that of the list as it is.</param>
/// <param name="Changed">Ids of the items of `list` that the meals would put on or whose amount they would change: the list has no unticked item of that food (for an unknown food: that text) with the same amount.</param>
/// <param name="ChangedByRecipe">The same for the held recipe, against the list with the meals on it. Empty without one.</param>
/// <param name="Things">What the meals need on their own, grouped as the list is.</param>
/// <param name="Stocked">True when the pantry holds a food or an own item that is not out.</param>
/// <param name="LeftOut">The foods on hand left out of what the meals need. Empty when `leaveOutPantry` is false.</param>
public sealed record WeekShoppingPreviewDetail(
    ShoppingListDetail List,
    IReadOnlyList<Guid> Changed,
    IReadOnlyList<Guid> ChangedByRecipe,
    IReadOnlyList<ThingsToBuyDetail> Things,
    bool Stocked,
    IReadOnlyList<LeftOutFoodDetail> LeftOut
);
