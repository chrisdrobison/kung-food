using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Replaces a menu's name, day and serving time. Its dishes stay.</summary>
public sealed record UpdateMenu(
    Caller Caller,
    Guid MenuId,
    string Name,
    DateOnly Date,
    TimeOnly ServeTime
) : IHouseholdScoped;
