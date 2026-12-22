using KungFood.Domain.Households;

namespace KungFood.Application.CookLog;

/// <summary>Replaces what a cook log entry holds. Who recorded it and when stay as they were.</summary>
public sealed record UpdateCookLogEntry(
    Caller Caller,
    Guid RecipeId,
    Guid EntryId,
    CookLogEntryInput Entry
) : IHouseholdScoped;
