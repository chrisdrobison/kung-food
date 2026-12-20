using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Takes a dish off a menu.</summary>
public sealed record RemoveMenuDish(Caller Caller, Guid MenuId, Guid DishId) : IHouseholdScoped;
