using KungFood.Domain.Households;

namespace KungFood.Application.CookLog;

/// <summary>Records that the caller cooked a recipe.</summary>
public sealed record RecordCookLogEntry(Caller Caller, Guid RecipeId, CookLogDraft Entry)
    : IHouseholdScoped;
