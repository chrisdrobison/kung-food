using KungFood.Domain.Eaters;

namespace KungFood.Domain.Planning;

/// <summary>A night to propose for: who eats and the most minutes the cook has, or none.</summary>
public sealed record ProposalNight(DateOnly Day, IReadOnlyList<Eater> Eaters, int? BudgetMinutes);
