using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>
/// Checks meals someone else chose against the night rules, saving nothing: each pick's day, recipe and eaters (everyone when none),
/// and the time limit, in minutes, of the days that have one. At most <paramref name="MaxPicks"/> picks.
/// </summary>
public sealed record CheckMealPicks(
    Caller Caller,
    IReadOnlyList<ProposalPick> Picks,
    IReadOnlyList<PlanDayBudget> Budgets,
    int MaxPicks = WeekProposer.MaxPicks
) : IHouseholdScoped;
