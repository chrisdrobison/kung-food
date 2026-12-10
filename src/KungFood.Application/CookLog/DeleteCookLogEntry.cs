using KungFood.Domain.Households;

namespace KungFood.Application.CookLog;

/// <summary>Deletes a cook log entry with its verdicts.</summary>
public sealed record DeleteCookLogEntry(Caller Caller, Guid RecipeId, Guid EntryId)
    : IHouseholdScoped;
