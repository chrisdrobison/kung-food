namespace KungFood.Contracts;

/// <summary>A recipe to put on the shopping list, or to put there again.</summary>
/// <param name="Scale">The factor the recipe is scaled by, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
/// <param name="LeftOut">The ids of ingredient lines not to add. An id that is not a line of the recipe is ignored. Omitted means none.</param>
public sealed record AddRecipeToShoppingListRequest(Fraction? Scale, IReadOnlyList<Guid>? LeftOut);
