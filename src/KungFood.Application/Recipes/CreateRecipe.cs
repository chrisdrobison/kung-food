using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Creates a recipe in the caller's household from parts the caller has already structured.</summary>
public sealed record CreateRecipe(
    Caller Caller,
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups
) : IHouseholdScoped;
