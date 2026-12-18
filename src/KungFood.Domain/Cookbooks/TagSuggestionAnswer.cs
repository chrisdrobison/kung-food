namespace KungFood.Domain.Cookbooks;

/// <summary>What a model made of a cookbook's recipes: tags, each with recipe numbers, in the shape it is asked for.</summary>
public sealed record TagSuggestionAnswer(IReadOnlyList<SuggestedTagAnswer> Tags);
