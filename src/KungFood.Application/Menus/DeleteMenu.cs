using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Deletes a menu and its dishes. Recipes stay.</summary>
public sealed record DeleteMenu(Caller Caller, Guid MenuId) : IHouseholdScoped;
