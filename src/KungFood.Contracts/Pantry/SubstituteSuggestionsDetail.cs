namespace KungFood.Contracts;

/// <summary>What a model suggested for a recipe's lines to buy. Nothing is kept: the line stays to buy.</summary>
/// <param name="Suggestions">One for each line that has one, in recipe order. Empty when nothing fits or nothing was asked.</param>
public sealed record SubstituteSuggestionsDetail(
    IReadOnlyList<SubstituteSuggestionDetail> Suggestions
);
