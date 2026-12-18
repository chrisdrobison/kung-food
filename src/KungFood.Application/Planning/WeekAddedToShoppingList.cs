using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>What adding a week to the shopping list did: how many recipes went on, which of them replaced an earlier share, the list's new version, the week, and the foods on hand that were left out.</summary>
public sealed record WeekAddedToShoppingList(
    int RecipesAdded,
    IReadOnlyList<Guid> ReplacedRecipeIds,
    long ShoppingListVersion,
    WeekPlanView Week,
    IReadOnlyList<LeftOutFood> LeftOut
);
