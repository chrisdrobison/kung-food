namespace KungFood.Contracts;

/// <summary>A time the recipe was cooked.</summary>
/// <param name="CookedOn">The calendar date the member cooked it, as they live it (the client's own date, <c>yyyy-MM-dd</c>). Not more than a day after the server's UTC date, and not before 1900.</param>
/// <param name="Scale">The factor the recipe was scaled by, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
/// <param name="Note">A note, at most 1000 characters. Omitted or blank means none.</param>
/// <param name="Verdicts">One verdict per eater who gave one, each eater at most once. An eater with no verdict is left out.</param>
/// <param name="PlannedMeal">The planned recipe meal of this recipe the entry answers, when recorded from the week plan. It must be in the household's plan for that week, with no entry yet. A meal that was skipped is no longer skipped once it is recorded.</param>
public sealed record NewCookLogEntry(
    DateOnly? CookedOn,
    Fraction? Scale,
    string? Note,
    IReadOnlyList<CookLogVerdictRequest>? Verdicts,
    CookLogPlannedMeal? PlannedMeal = null
);
