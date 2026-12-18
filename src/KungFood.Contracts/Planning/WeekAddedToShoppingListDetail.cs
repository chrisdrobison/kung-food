namespace KungFood.Contracts;

/// <summary>What adding a week to the shopping list did.</summary>
/// <param name="RecipesAdded">How many recipes went on the list.</param>
/// <param name="ReplacedRecipeIds">The recipes among them that were already on the list and had their share replaced.</param>
/// <param name="ShoppingListVersion">The shopping list's version after the change.</param>
/// <param name="Week">The week as it is now, with the time it was added.</param>
/// <param name="LeftOut">The foods on hand that were left out, each once, in the order the week first uses them. Staples are left out and not named. Empty when nothing was left out.</param>
public sealed record WeekAddedToShoppingListDetail(
    int RecipesAdded,
    IReadOnlyList<Guid> ReplacedRecipeIds,
    long ShoppingListVersion,
    WeekPlanDetail Week,
    IReadOnlyList<LeftOutFoodDetail> LeftOut
);
