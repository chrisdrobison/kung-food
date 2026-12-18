namespace KungFood.Domain.Pantry;

/// <summary>What a model made of the lines of a recipe that are to buy: its suggestions.</summary>
public sealed record SubstituteSuggestionAnswer(
    IReadOnlyList<SubstituteSuggestionItem> Suggestions
);
