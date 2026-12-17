namespace KungFood.Contracts;

/// <summary>Recipes of a cookbook that look alike, directly or through one another.</summary>
/// <param name="RecipeIds">Two or more, in the cookbook's order.</param>
/// <param name="Reasons">Each reason that links two recipes of the group, once, in the order of the enum.</param>
public sealed record CookbookDuplicateGroup(
    IReadOnlyList<Guid> RecipeIds,
    IReadOnlyList<CookbookDuplicateReason> Reasons
);
