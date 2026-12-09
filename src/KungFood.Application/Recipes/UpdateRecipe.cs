using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Replaces a recipe's title, groups, lines and steps with the given ones, in the given order.
/// Parts that carry an id of the recipe keep it; parts without one are new; parts left out are removed. The same goes for the yield, times and notes in <paramref name="Facts"/>.
/// </summary>
/// <param name="Version">The version the editor started from; a different stored version refuses the update.</param>
public sealed record UpdateRecipe(
    Caller Caller,
    Guid RecipeId,
    int? Version,
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups,
    RecipeFactsDraft? Facts = null
) : IHouseholdScoped;
