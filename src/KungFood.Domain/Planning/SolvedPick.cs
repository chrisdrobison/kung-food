namespace KungFood.Domain.Planning;

/// <summary>A recipe the solver chose for a night, with how it sits in the rest of the week.</summary>
public sealed record SolvedPick(WeekCandidate Candidate, WeekLinks Links);
