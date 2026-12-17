namespace KungFood.Contracts;

/// <summary>What a model suggests for a cookbook's recipes in no section. Nothing is saved.</summary>
/// <param name="Sections">The sections the cookbook has, in its order, then new ones in the order they are suggested; empty when there is nothing to suggest.</param>
public sealed record CookbookSectionSuggestions(IReadOnlyList<SuggestedCookbookSection> Sections);
