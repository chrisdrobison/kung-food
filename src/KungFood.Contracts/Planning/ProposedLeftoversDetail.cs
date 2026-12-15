namespace KungFood.Contracts;

/// <summary>The meal a leftovers night is of.</summary>
/// <param name="SourceDay">The day the recipe is cooked, <c>yyyy-MM-dd</c>; one to three days before the leftovers night.</param>
/// <param name="RecipeId">The recipe the leftovers are of. Pass it as `recipeId` of a pick with `leftovers` true.</param>
/// <param name="Title">The recipe's title.</param>
public sealed record ProposedLeftoversDetail(DateOnly SourceDay, Guid RecipeId, string Title);
