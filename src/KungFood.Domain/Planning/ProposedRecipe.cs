namespace KungFood.Domain.Planning;

/// <summary>A recipe proposed for a day, with the facts that put it there as short phrases.</summary>
public sealed record ProposedRecipe(Guid RecipeId, string Title, IReadOnlyList<string> Reasons);
