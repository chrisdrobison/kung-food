namespace KungFood.Domain.Planning;

/// <summary>
/// What a proposal is made from. <paramref name="Days"/> are the days to fill. <paramref name="Today"/> is the caller's own date.
/// <paramref name="Without"/> are recipes to leave out.
/// </summary>
public sealed record WeekProposalFacts(
    IReadOnlyList<ProposalRecipe> Recipes,
    IReadOnlyList<ProposalVerdict> Verdicts,
    IReadOnlyDictionary<Guid, DateOnly> LastCooked,
    IReadOnlySet<Guid> PlannedThisWeek,
    IReadOnlySet<Guid> PlannedLastWeek,
    IReadOnlyList<DateOnly> Days,
    DateOnly Today,
    IReadOnlySet<Guid> Without
);
