namespace KungFood.Application.Planning;

/// <summary>
/// What to know of one night to propose for: <paramref name="EaterIds"/> null means every current eater, and
/// <paramref name="BudgetMinutes"/> null means no time limit.
/// </summary>
public sealed record ProposalNightInput(
    DateOnly Day,
    IReadOnlyList<Guid>? EaterIds = null,
    int? BudgetMinutes = null
);
