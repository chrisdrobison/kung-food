using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Makes a menu with no dishes. The serving time is kept to the minute.</summary>
public sealed record CreateMenu(
    Caller Caller,
    string Name,
    DateOnly Date,
    TimeOnly ServeTime,
    int? People = null
) : IHouseholdScoped;
