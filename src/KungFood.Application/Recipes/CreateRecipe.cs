using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>Creates a recipe in the caller's household from parts the caller has already structured. With an import id the recipe is saved from that import's draft and carries its provenance. When the import holds a kept copy of the page's photo and <paramref name="KeepPhoto"/> is true, the recipe's photo is that copy; otherwise the copy is removed. Without an import id, <paramref name="Provenance"/> is kept as the recipe's source; only an interactor that knows where the recipe came from gives it.</summary>
public sealed record CreateRecipe(
    Caller Caller,
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups,
    Guid? ImportId = null,
    bool AiReviewed = false,
    bool KeepPhoto = true,
    RecipeFactsDraft? Facts = null,
    RecipeProvenance? Provenance = null
) : IHouseholdScoped;
