namespace KungFood.Domain.Planning;

/// <summary>A night to fill and the recipes that may be cooked on it.</summary>
public sealed record SolverNight(DateOnly Day, IReadOnlyList<WeekCandidate> Candidates);
