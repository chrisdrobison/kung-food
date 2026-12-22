using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>Creates a recipe from parts the caller has already structured, or from an import's draft when it names an import.</summary>
/// <param name="KeepPhoto">Whether the import's copy of the page's photo becomes the recipe's; otherwise the copy is removed.</param>
/// <param name="Provenance">The recipe's source, for a recipe with no import.</param>
public sealed record CreateRecipe(
    Caller Caller,
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups,
    Guid? ImportId = null,
    bool KeepPhoto = true,
    RecipeFactsDraft? Facts = null,
    RecipeProvenance? Provenance = null
) : IHouseholdScoped;
