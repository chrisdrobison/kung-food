using KungFood.Domain.Households;

namespace KungFood.Application.CookbookActivity;

/// <summary>Marks the caller's activity in a cookbook seen through the given time, or now when that is later. A mark never moves back.</summary>
public sealed record MarkCookbookActivitySeen(
    Caller Caller,
    Guid CookbookId,
    DateTimeOffset Through
) : IHouseholdScoped;
