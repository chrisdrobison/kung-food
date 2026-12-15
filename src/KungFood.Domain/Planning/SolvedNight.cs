namespace KungFood.Domain.Planning;

/// <summary>
/// What the solver chose for one night: a pick and up to <see cref="WeekSolver.Alternates"/> alternates, none when no recipe is left; or
/// <paramref name="Leftovers"/>. <paramref name="CoversLeftovers"/> says a leftovers night is of the pick, so it is cooked for two.
/// </summary>
public sealed record SolvedNight(
    DateOnly Day,
    SolvedPick? Pick,
    IReadOnlyList<SolvedPick> Alternates,
    SolvedLeftovers? Leftovers = null,
    bool CoversLeftovers = false
);
