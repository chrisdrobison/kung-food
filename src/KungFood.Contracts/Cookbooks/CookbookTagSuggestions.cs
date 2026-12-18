namespace KungFood.Contracts;

/// <summary>What a model suggests as tags for a cookbook's recipes. Nothing is saved.</summary>
/// <param name="Tags">The tags the household has first, most used first, then new ones in the order they are suggested; empty when there is nothing to suggest.</param>
public sealed record CookbookTagSuggestions(IReadOnlyList<SuggestedCookbookTag> Tags);
