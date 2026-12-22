using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

public sealed record RemoveMenuDish(Caller Caller, Guid MenuId, Guid DishId) : IHouseholdScoped;
