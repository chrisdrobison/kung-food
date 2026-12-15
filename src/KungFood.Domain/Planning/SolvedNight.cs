namespace KungFood.Domain.Planning;

/// <summary>What the solver chose for one night: a pick and up to <see cref="WeekSolver.Alternates"/> alternates, none when no recipe is left.</summary>
public sealed record SolvedNight(
    DateOnly Day,
    SolvedPick? Pick,
    IReadOnlyList<SolvedPick> Alternates
);
