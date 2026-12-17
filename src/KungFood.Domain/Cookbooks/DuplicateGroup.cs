namespace KungFood.Domain.Cookbooks;

/// <summary>Recipes of one cookbook that look alike, directly or through one another.</summary>
/// <param name="RecipeIds">Two or more, in the cookbook's order.</param>
/// <param name="Reasons">Each reason that links a pair in the group, once, in enum order.</param>
public sealed record DuplicateGroup(
    IReadOnlyList<Guid> RecipeIds,
    IReadOnlyList<LookalikeReason> Reasons
);
