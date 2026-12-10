namespace KungFood.Contracts;

/// <summary>The order a cookbook's recipes are to be in.</summary>
/// <param name="RecipeIds">Every recipe the cookbook holds, each once, first to last. Anything else is refused.</param>
public sealed record CookbookOrder(IReadOnlyList<Guid>? RecipeIds);
