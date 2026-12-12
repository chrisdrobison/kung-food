namespace KungFood.Web.Mcp.Outputs;

/// <param name="Kind">recipe, eating-out or leftovers.</param>
/// <param name="Title">The recipe's title; for leftovers, that of the meal they are of. Null for eating out.</param>
/// <param name="Scale">The exact scale the recipe is cooked at, a whole number or a fraction such as 3/2.</param>
/// <param name="Eaters">Who eats it, by name.</param>
/// <param name="Outcome">none, cooked or not-cooked.</param>
/// <param name="Verdicts">For a cooked meal, each eater's verdict such as "Sam: loved".</param>
/// <param name="FoodConflicts">Foods in the recipe that one of the meal's eaters does not eat, such as "Sam: peanuts (allergy)". Only foods the catalogue recognises are checked, so none is not a promise of safety.</param>
/// <param name="RecipeDeleted">True when the recipe was deleted since it was planned; the title is the one kept.</param>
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
    bool RecipeDeleted
);
