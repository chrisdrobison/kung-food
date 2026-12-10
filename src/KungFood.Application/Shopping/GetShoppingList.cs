using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Reads the caller's household's shopping list, grouped by aisle.</summary>
public sealed record GetShoppingList(Caller Caller) : IHouseholdScoped;
