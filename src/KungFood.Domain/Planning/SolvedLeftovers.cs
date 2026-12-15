namespace KungFood.Domain.Planning;

/// <summary>A night the solver gave to leftovers: <paramref name="SourceNight"/> is the index, among the nights given, of the night it is of.</summary>
public sealed record SolvedLeftovers(int SourceNight);
