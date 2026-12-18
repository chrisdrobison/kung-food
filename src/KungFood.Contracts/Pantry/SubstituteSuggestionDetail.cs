namespace KungFood.Contracts;

/// <summary>What a model suggested for one line of a recipe that is to buy, after the guards.</summary>
/// <param name="LineId">The ingredient line's id.</param>
/// <param name="Foods">The names of 1 to 3 catalogue foods on hand to try, each once.</param>
/// <param name="Sentence">One short sentence on how the dish changes, or null when it did not pass the guards.</param>
public sealed record SubstituteSuggestionDetail(
    Guid LineId,
    IReadOnlyList<string> Foods,
    string? Sentence
);
