namespace KungFood.Domain.Pantry;

/// <summary>A suggestion that passed the guards: the foods on hand to try for a line and, when it passed too, how the dish changes.</summary>
public sealed record SubstituteSuggestion(
    Guid LineId,
    IReadOnlyList<string> Foods,
    string? Sentence
);
