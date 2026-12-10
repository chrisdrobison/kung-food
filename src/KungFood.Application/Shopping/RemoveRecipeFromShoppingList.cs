using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Takes a recipe's share off every item; an item left with no contributions goes.</summary>
public sealed record RemoveRecipeFromShoppingList(Caller Caller, Guid RecipeId) : IHouseholdScoped;
