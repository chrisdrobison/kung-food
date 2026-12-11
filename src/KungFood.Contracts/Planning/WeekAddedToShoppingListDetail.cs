namespace KungFood.Contracts;

/// <summary>What adding a week to the shopping list did.</summary>
/// <param name="RecipesAdded">How many recipes went on the list.</param>
/// <param name="ReplacedRecipeIds">The recipes among them that were already on the list and had their share replaced.</param>
/// <param name="ShoppingListVersion">The shopping list's version after the change.</param>
/// <param name="Week">The week as it is now, with the time it was added.</param>
public sealed record WeekAddedToShoppingListDetail(
    int RecipesAdded,
    IReadOnlyList<Guid> ReplacedRecipeIds,
    long ShoppingListVersion,
    WeekPlanDetail Week
);
