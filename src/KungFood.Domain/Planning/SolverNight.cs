namespace KungFood.Domain.Planning;

/// <summary>A night to fill and the recipes that may be cooked on it. A <paramref name="Locked"/> night has the one candidate that was kept and is never leftovers.</summary>
public sealed record SolverNight(
    DateOnly Day,
    IReadOnlyList<WeekCandidate> Candidates,
    bool Locked = false
);
