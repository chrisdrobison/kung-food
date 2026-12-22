using KungFood.Application.Recipes;
using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>
/// An editing household saves a recipe of a cookbook shared with it, as <see cref="UpdateRecipe"/> does for its own.
/// Tags in <paramref name="Facts"/> are ignored: the recipe keeps the tags it has, since the editing household is never shown them.
/// </summary>
public sealed record UpdateSharedRecipe(
    Caller Caller,
    Guid CookbookId,
    Guid RecipeId,
    int? Version,
    string? Title,
    IReadOnlyList<IngredientGroupInput> IngredientGroups,
    IReadOnlyList<StepGroupInput> StepGroups,
    RecipeFactsInput? Facts = null
) : IHouseholdScoped;
