using KungFood.Domain.Households;

namespace KungFood.Application.CookLog;

/// <summary>Records that the caller cooked a recipe, optionally as the answer to a planned meal of it.</summary>
public sealed record RecordCookLogEntry(
    Caller Caller,
    Guid RecipeId,
    CookLogEntryInput Entry,
    PlannedMealReference? PlannedMeal = null
) : IHouseholdScoped;
