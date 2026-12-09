using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Creates a recipe in the caller's household from parts the caller has already structured. With an import id the recipe is saved from that import's draft and carries its provenance.</summary>
public sealed record CreateRecipe(
    Caller Caller,
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups,
    Guid? ImportId = null,
    bool AiReviewed = false
) : IHouseholdScoped;
