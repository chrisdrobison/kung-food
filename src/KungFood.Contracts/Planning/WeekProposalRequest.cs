namespace KungFood.Contracts;

/// <summary>What to propose meals for.</summary>
/// <param name="Days">The days to fill, <c>yyyy-MM-dd</c>: at least one, each a different day of the week and not before <c>today</c>.</param>
/// <param name="Today">The caller's own date, <c>yyyy-MM-dd</c>. The server does not know what day it is where the household lives.</param>
/// <param name="Without">Recipes to leave out, at most 100; the ones an earlier answer showed, when asking for others.</param>
/// <param name="Nights">Who eats and the time limit of some of the `days`; a day with no entry is for everyone with no limit.</param>
public sealed record WeekProposalRequest(
    IReadOnlyList<DateOnly> Days,
    DateOnly Today,
    IReadOnlyList<Guid>? Without = null,
    IReadOnlyList<ProposalNightRequest>? Nights = null
);
