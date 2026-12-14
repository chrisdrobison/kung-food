namespace KungFood.Contracts;

/// <summary>Who eats on a day being proposed for, and how long the cook has.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>; one of the request's `days`, named once.</param>
/// <param name="EaterIds">The eaters of that night; leave out for everyone in the household. Not empty, each once, each in the household.</param>
/// <param name="BudgetMinutes">The most minutes a recipe may take, 5 to 600; leave out for no limit. A recipe with no total time passes it but ranks lower.</param>
public sealed record ProposalNightRequest(
    DateOnly Day,
    IReadOnlyList<Guid>? EaterIds = null,
    int? BudgetMinutes = null
);
