using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What the planner weighs for one week, as an assistant reads it: the days still open, the eaters by name, the recipes cooked most
/// recently, the foods on hand and the household's tags. <paramref name="MoreCooked"/> and <paramref name="MorePantry"/> count what the caps left out.
/// </summary>
public sealed record PlanningContext(
    DateOnly Monday,
    DateOnly Today,
    IReadOnlyList<DateOnly> OpenDays,
    IReadOnlyList<Eater> Eaters,
    IReadOnlyList<PlanningRecipe> Recipes,
    int MoreCooked,
    IReadOnlyList<PlanningFood> Pantry,
    int MorePantry,
    IReadOnlyList<RecipeTagCount> Tags
);
