using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Replaces a menu's name, day, serving time and people. Its dishes stay, rescaled as <c>MenuRules.Change</c> says.</summary>
public sealed record UpdateMenu(
    Caller Caller,
    Guid MenuId,
    string Name,
    DateOnly Date,
    TimeOnly ServeTime,
    int? People = null
) : IHouseholdScoped;
