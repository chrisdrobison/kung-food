using KungFood.Kitchen;

namespace KungFood.Domain.CookLog;

/// <summary>One time a recipe was cooked. It is not part of the recipe's versions.</summary>
/// <param name="CookedOn">The calendar date the member gave; no time zone is applied.</param>
/// <param name="Scale">The exact factor the recipe was scaled by.</param>
/// <param name="PlannedMealId">The planned meal the entry answers, which need not still exist.</param>
public sealed record CookLogEntry(
    Guid Id,
    Guid RecipeId,
    DateOnly CookedOn,
    Rational Scale,
    string? Note,
    Guid RecordedBy,
    DateTimeOffset RecordedAt,
    IReadOnlyList<EaterVerdict> Verdicts,
    Guid? PlannedMealId = null
);
