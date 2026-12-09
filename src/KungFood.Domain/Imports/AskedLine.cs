namespace KungFood.Domain.Imports;

/// <summary>A line the parser was unsure of or doubtful about, as it is sent to a model: its position among the draft's lines, its text and what the parser could guess.</summary>
public sealed record AskedLine(
    int Index,
    string Text,
    string? GuessFood,
    string? GuessNote,
    string? GuessUnit
);
