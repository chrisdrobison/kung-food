using KungFood.Kitchen;

namespace KungFood.Domain.CookLog;

/// <summary>
/// One time a recipe was cooked. <paramref name="CookedOn"/> is the calendar date the member gave, as they live it; no time zone
/// is applied to it. <paramref name="Scale"/> is the exact factor the recipe was scaled by. An entry is not part of the recipe's versions.
/// <paramref name="PlannedMealId"/> is the planned meal the entry answers, when it was recorded from the week plan; the meal need not still exist.
/// </summary>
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
