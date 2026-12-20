using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>The caller's household's menus by date, then serving time.</summary>
public sealed record ListMenus(Caller Caller) : IHouseholdScoped;
