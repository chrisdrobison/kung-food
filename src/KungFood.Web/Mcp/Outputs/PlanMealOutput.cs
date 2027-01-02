namespace KungFood.Web.Mcp.Outputs;

/// <param name="Kind">recipe, eating-out, leftovers or custom (something else the person named).</param>
/// <param name="Title">The recipe's title; for leftovers, that of the meal they are of; for custom, the one the person typed. Null for eating out and for leftovers that name no meal.</param>
/// <param name="Scale">The exact scale the recipe is cooked at, a whole number or a fraction such as 3/2.</param>
/// <param name="Eaters">Who eats it, by name.</param>
/// <param name="Outcome">none, cooked or not-cooked.</param>
/// <param name="Verdicts">For a cooked meal, each eater's verdict such as "Sam: loved".</param>
/// <param name="FoodConflicts">Foods in the recipe that one of the meal's eaters does not eat, such as "Sam: peanuts (allergy)".</param>
/// <param name="RecipeDeleted">True when the recipe was deleted since it was planned; the title is the one kept.</param>
/// <param name="PutOnShoppingList">True when the meal was put on the shopping list at the scale it has now; its items may have been bought or removed since.</param>
internal sealed record PlanMealOutput(
    Guid Id,
    string Kind,
    string? Title,
    Guid? RecipeId,
    string Scale,
    IReadOnlyList<string> Eaters,
    bool Everyone,
    string? Note,
    string Outcome,
    IReadOnlyList<string> Verdicts,
    IReadOnlyList<string> FoodConflicts,
    bool RecipeDeleted,
    bool PutOnShoppingList
);
