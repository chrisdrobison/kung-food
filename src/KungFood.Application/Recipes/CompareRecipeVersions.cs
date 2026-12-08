using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>What changed in a recipe from one of its saved versions to another.</summary>
/// <param name="From">The version to compare from.</param>
/// <param name="To">The version to compare to.</param>
public sealed record CompareRecipeVersions(Caller Caller, Guid RecipeId, int From, int To)
    : IHouseholdScoped;
