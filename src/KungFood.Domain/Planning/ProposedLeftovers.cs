namespace KungFood.Domain.Planning;

/// <summary>The recipe meal a leftovers night is of: the day it is cooked on and its recipe.</summary>
public sealed record ProposedLeftovers(DateOnly SourceDay, Guid RecipeId, string Title);
