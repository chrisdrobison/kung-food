namespace KungFood.Domain.Pantry;

/// <summary>One suggestion as the model gave it: the number of a to-buy line, the names of the foods to use and one sentence.</summary>
public sealed record SubstituteSuggestionItem(
    int Line,
    IReadOnlyList<string> Foods,
    string Sentence
);
